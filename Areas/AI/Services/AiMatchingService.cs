using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.AI;
using NEXUS_Masterpiece_Orange.Core.Interfaces;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;

public class AiMatchingService(NexusDbContext dbContext) : IAiMatchingService
{
    public async Task<AiMatchResponse> MatchAsync(int userId, AiMatchRequest request, CancellationToken cancellationToken)
    {
        System.ComponentModel.DataAnnotations.Validator.ValidateObject(request,new System.ComponentModel.DataAnnotations.ValidationContext(request),true);
        if (!await dbContext.Users.AnyAsync(u=>u.Id==userId&&u.Status=="active",cancellationToken)) throw new InvalidOperationException("An active account is required.");
        await using var transaction=await dbContext.Database.BeginTransactionAsync(cancellationToken);
        // Save the request under its owner before building recommendations.
        var query = new AiQuery
        {
            UserId = userId,
            Purpose = request.Kind == "space" ? "spaces" : "experts",
            Prompt = request.Prompt?.Trim() ?? string.Empty,
            InputJson = JsonSerializer.Serialize(request),
            Provider = "nexus-rules",
            Model = "match-v1",
            Status = "running",
            CreatedAt = DateTime.UtcNow
        };
        dbContext.AiQueries.Add(query);
        await dbContext.SaveChangesAsync(cancellationToken);

        var matches = request.Kind == "space"
            ? await MatchSpacesAsync(request, cancellationToken)
            : await MatchExpertsAsync(request, cancellationToken);

        var ranked = matches.OrderByDescending(item => item.Score)
            .ThenByDescending(item => item.Rating)
            .Take(10)
            .ToArray();
        query.Status = "completed";
        query.CompletedAt = DateTime.UtcNow;
        foreach (var item in ranked.Select((value, index) => new { value, index }))
        {
            dbContext.AiRecommendations.Add(new AiRecommendation
            {
                QueryId = query.Id,
                SpaceId = request.Kind == "space" ? item.value.Id : null,
                ExpertId = request.Kind == "expert" ? item.value.Id : null,
                Rank = item.index + 1,
                Score = item.value.Score,
                Reason = item.value.Reason
            });
        }
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new AiMatchResponse(query.Id, request.Kind, query.CreatedAt, ranked.Select(ToResponse).ToArray());
    }

    public async Task<AiMatchResponse?> GetQueryAsync(int userId, int queryId, CancellationToken cancellationToken)
    {
        // UserId is part of the query filter, so ids from another account return no data.
        var query = await dbContext.AiQueries.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == queryId && item.UserId == userId, cancellationToken);
        if (query is null) return null;

        var recommendations = await dbContext.AiRecommendations.AsNoTracking()
            .Where(item => item.QueryId == query.Id)
            .OrderBy(item => item.Rank)
            .ToListAsync(cancellationToken);
        var responseItems = query.Purpose == "spaces"
            ? await LoadSpaceRecommendationsAsync(recommendations, cancellationToken)
            : await LoadExpertRecommendationsAsync(recommendations, cancellationToken);
        return new AiMatchResponse(query.Id, query.Purpose == "spaces" ? "space" : "expert", query.CreatedAt, responseItems);
    }

    private async Task<List<RankedMatch>> MatchSpacesAsync(AiMatchRequest request, CancellationToken cancellationToken)
    {
        var query = dbContext.Spaces.AsNoTracking().Where(item => item.Status == "active");
        if (!string.IsNullOrWhiteSpace(request.City)) query = query.Where(item => item.City.Contains(request.City.Trim()));
        if (!string.IsNullOrWhiteSpace(request.Area)) query = query.Where(item => item.Area.Contains(request.Area.Trim()));
        if (request.MaxPrice.HasValue) query = query.Where(item => item.DailyPrice <= request.MaxPrice.Value);

        var spaces = await query.OrderByDescending(item => item.RatingAvg).Take(250).ToListAsync(cancellationToken);
        return spaces.Select(space =>
        {
            var text = $"{space.Name} {space.Description} {space.Area} {space.City}";
            var keywordScore = KeywordScore(request.Prompt, text);
            var score = 30m + keywordScore;
            if (!string.IsNullOrWhiteSpace(request.City)) score += 25m;
            if (!string.IsNullOrWhiteSpace(request.Area)) score += 20m;
            if (request.MaxPrice.HasValue) score += 15m;
            var reason = BuildReason(request, keywordScore > 0);
            return new RankedMatch(space.Id, space.Name, space.Description ?? "Workspace available for booking.",
                space.DailyPrice, space.RatingAvg ?? 0m, Math.Min(100m, score), reason);
        }).ToList();
    }

    private async Task<List<RankedMatch>> MatchExpertsAsync(AiMatchRequest request, CancellationToken cancellationToken)
    {
        var query = from expert in dbContext.Experts.AsNoTracking()
                    join user in dbContext.Users.AsNoTracking() on expert.UserId equals user.Id
                    where expert.Status == "approved" && user.Status == "active" && user.Role == "expert"
                    select new { Expert = expert, User = user };
        if (request.MaxPrice.HasValue) query = query.Where(item => item.Expert.HourlyRate <= request.MaxPrice.Value);
        if (!string.IsNullOrWhiteSpace(request.City)) query = query.Where(item => item.User.City == request.City.Trim());

        var experts = await query.OrderByDescending(item=>item.Expert.RatingAvg).ThenBy(item=>item.Expert.Id).Take(250).ToListAsync(cancellationToken);
        var ids = experts.Select(item => item.Expert.Id).ToArray();
        var skills = await (from expertSkill in dbContext.ExpertSkills.AsNoTracking()
                            join skill in dbContext.Skills.AsNoTracking() on expertSkill.SkillId equals skill.Id
                            where ids.Contains(expertSkill.ExpertId)
                            select new { expertSkill.ExpertId, skill.Name })
            .ToListAsync(cancellationToken);
        var skillsByExpert = skills.GroupBy(item => item.ExpertId)
            .ToDictionary(group => group.Key, group => string.Join(' ', group.Select(item => item.Name)));

        return experts.Select(item =>
        {
            var skillText = skillsByExpert.GetValueOrDefault(item.Expert.Id, string.Empty);
            var matchText = $"{item.Expert.Title} {item.Expert.Bio} {skillText} {item.User.City}";
            var keywordScore = KeywordScore(request.Prompt, matchText);
            var score = 35m + keywordScore;
            if (!string.IsNullOrWhiteSpace(request.City)) score += 20m;
            if (request.MaxPrice.HasValue) score += 15m;
            var reason = BuildReason(request, keywordScore > 0);
            return new RankedMatch(item.Expert.Id, item.User.Name, item.Expert.Title,
                item.Expert.HourlyRate, item.Expert.RatingAvg ?? 0m, Math.Min(100m, score), reason);
        }).ToList();
    }

    private async Task<IReadOnlyList<AiMatchRecommendationResponse>> LoadSpaceRecommendationsAsync(
        List<AiRecommendation> recommendations, CancellationToken cancellationToken)
    {
        var ids = recommendations.Where(item => item.SpaceId.HasValue).Select(item => item.SpaceId!.Value).ToArray();
        var spaces = await dbContext.Spaces.AsNoTracking().Where(item => ids.Contains(item.Id) && item.Status == "active" && dbContext.Users.Any(u=>u.Id==item.OwnerId&&u.Status=="active"))
            .ToDictionaryAsync(item => item.Id, cancellationToken);
        return recommendations.Where(item => item.SpaceId.HasValue && spaces.ContainsKey(item.SpaceId.Value))
            .Select(item =>
            {
                var space = spaces[item.SpaceId!.Value];
                return new AiMatchRecommendationResponse(space.Id, space.Name, space.Description ?? "Workspace available for booking.",
                    space.DailyPrice, item.Score, item.Reason);
            }).ToArray();
    }

    private async Task<IReadOnlyList<AiMatchRecommendationResponse>> LoadExpertRecommendationsAsync(
        List<AiRecommendation> recommendations, CancellationToken cancellationToken)
    {
        var ids = recommendations.Where(item => item.ExpertId.HasValue).Select(item => item.ExpertId!.Value).ToArray();
        var experts = await (from expert in dbContext.Experts.AsNoTracking()
                             join user in dbContext.Users.AsNoTracking() on expert.UserId equals user.Id
                             where ids.Contains(expert.Id) && expert.Status == "approved" && user.Status == "active"
                             select new { Expert = expert, User = user }).ToDictionaryAsync(item => item.Expert.Id, cancellationToken);
        return recommendations.Where(item => item.ExpertId.HasValue && experts.ContainsKey(item.ExpertId.Value))
            .Select(item =>
            {
                var expert = experts[item.ExpertId!.Value];
                return new AiMatchRecommendationResponse(expert.Expert.Id, expert.User.Name, expert.Expert.Title,
                    expert.Expert.HourlyRate, item.Score, item.Reason);
            }).ToArray();
    }

    private static decimal KeywordScore(string? prompt, string candidateText)
    {
        if (string.IsNullOrWhiteSpace(prompt)) return 0m;
        var words = prompt.Split([' ', ',', '.', ';', ':', '-', '_'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(word => word.Length > 2)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(20)
            .ToArray();
        if (words.Length == 0) return 0m;
        var hits = words.Count(word => candidateText.Contains(word, StringComparison.OrdinalIgnoreCase));
        return Math.Round(30m * hits / words.Length, 2);
    }

    private static string BuildReason(AiMatchRequest request, bool keywordsMatched)
    {
        var reasons = new List<string>();
        if (!string.IsNullOrWhiteSpace(request.City)) reasons.Add("city");
        if (!string.IsNullOrWhiteSpace(request.Area)) reasons.Add("area");
        if (request.MaxPrice.HasValue) reasons.Add("budget");
        if (keywordsMatched) reasons.Add("search terms");
        return reasons.Count == 0 ? "Recommended based on current ratings." : "Matches your " + string.Join(", ", reasons) + ".";
    }

    private static AiMatchRecommendationResponse ToResponse(RankedMatch item) => new(
        item.Id, item.Name, item.Description, item.Price, item.Score, item.Reason);

    private sealed record RankedMatch(int Id, string Name, string Description, decimal Price, decimal Rating, decimal Score, string Reason);
}
