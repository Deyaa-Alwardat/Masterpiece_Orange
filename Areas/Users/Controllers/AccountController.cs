using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Common.Services;
using NEXUS_Masterpiece_Orange.Areas.Common.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Users.Services;
using NEXUS_Masterpiece_Orange.Core.Entities.AI;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Users.Controllers;

[Area("Users")]
public class AccountController(
    NexusDbContext dbContext,
    IPasswordHasher<User> passwordHasher,
    LoginThrottle loginThrottle,
    RegistrationCodes registrationCodes,
    IAntiforgery antiforgery,
    IWebHostEnvironment environment,
    VerificationDocumentService verificationDocuments,
    IEmailSender emailSender,
    IConfiguration configuration,
    BrowserPushService browserPush,
    ILogger<AccountController> logger) : Controller
{
    private static readonly User DummyUser = new();
    private static readonly string DummyPasswordHash = new PasswordHasher<User>()
        .HashPassword(DummyUser, "NEXUS dummy credential used only to normalize sign-in work");

    [HttpGet]
    public IActionResult Register(string? role = null, string? next = null)
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction(nameof(Continue));
        ViewData["Role"] = ValidRole(role) ? role : "user";
        ViewData["Next"] = SafeNext(next);
        return Content(AuthPageHtml("register.html"), "text/html");
    }

    [HttpPost, ValidateAntiForgeryToken, Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("auth")]
    public async Task<IActionResult> SendRegistrationCode([FromForm] string email, CancellationToken cancellationToken)
    {
        email = (email ?? "").Trim().ToLowerInvariant();
        if (email.Length is 0 or > 150 || !System.Net.Mail.MailAddress.TryCreate(email, out var address) ||
            address.Address != email) return BadRequest();
        var code = registrationCodes.Issue(email);
        if (code is null) return StatusCode(429);
        try
        {
            await emailSender.SendRegistrationCodeAsync(email, code, cancellationToken);
            return NoContent();
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(exception, "Registration code delivery failed.");
            return StatusCode(503);
        }
    }

    [HttpPost, ValidateAntiForgeryToken, Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("auth")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult VerifyRegistrationCode([FromForm] string email, [FromForm] string code)
    {
        var ticket = registrationCodes.Verify((email ?? "").Trim().ToLowerInvariant(), code ?? "");
        return ticket is null ? BadRequest() : Ok(new { ticket });
    }

    [HttpPost, ValidateAntiForgeryToken, Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("auth")]
    [RequestSizeLimit(16 * 1024 * 1024), RequestFormLimits(MultipartBodyLengthLimit = 16 * 1024 * 1024)]
    public async Task<IActionResult> Register(RegisterViewModel model, CancellationToken cancellationToken)
    {
        SetAuthPageState(model.Role, model.Email, model.Name, null, model.City);
        ViewData["Title"] = model.Title ?? string.Empty;
        ViewData["CompanyName"] = model.CompanyName ?? string.Empty;
        ViewData["Industry"] = model.Industry ?? string.Empty;
        if (!ModelState.IsValid) return ShowRegisterError(model, "Please check the information and try again.");
        if (model.Role == "admin") return ShowRegisterError(model, "Admin accounts are managed by NEXUS.");
        if (model.Role == "expert" && string.IsNullOrWhiteSpace(model.Title))
            return ShowRegisterError(model, "Enter your professional headline.");
        if (model.Role == "company" && string.IsNullOrWhiteSpace(model.CompanyName))
            return ShowRegisterError(model, "Enter your company name.");
        string? portfolioUrl = null;
        if (model.Role is "expert" or "owner" or "company")
        {
            try
            {
                portfolioUrl = VerificationDocumentRules.ValidatePortfolioUrl(model.Role, model.PortfolioUrl);
                VerificationDocumentRules.Resolve(model.Role, model.VerificationDocumentTypes, model.VerificationDocumentType, model.VerificationFiles.Count, portfolioUrl is not null);
                if (model.VerificationFiles.Count > 0)
                    await verificationDocuments.ValidateFilesAsync(model.VerificationFiles, cancellationToken);
            }
            catch (InvalidOperationException exception) { return ShowRegisterError(model, exception.Message); }
        }

        var email = model.Email.Trim().ToLowerInvariant();
        if (!registrationCodes.Consume(email, model.EmailVerificationTicket))
            return ShowRegisterError(model, "Please verify your email again before creating your account.");
        User? registeredUser = null;
        try
        {
            if (await dbContext.Users.AnyAsync(user => user.Email == email, cancellationToken))
            {
                return ShowRegisterError(model, "We couldn't create an account with those details. Check the email or sign in.");
            }

            // Specialist accounts may sign in immediately, but their profiles and documents stay pending review.
            var user = new User
            {
                Name = model.Name.Trim(), Email = email, Role = model.Role,
                City = model.City?.Trim(), Status = "active"
            };
            user.PasswordHash = passwordHasher.HashPassword(user, model.Password);
            registeredUser = user;
            dbContext.Users.Add(user);
            await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
            if (!await PlatformAvailability.RegistrationsAllowedAsync(dbContext,cancellationToken))
                return ShowRegisterError(model,"New registrations are temporarily paused. Please try again later.");

            await dbContext.SaveChangesAsync(cancellationToken);

            if (model.Role == "expert")
            {
                var expert = new Expert { UserId = user.Id, Title = model.Title!.Trim(), HourlyRate = 0, Status = "pending" };
                dbContext.Experts.Add(expert);
                await dbContext.SaveChangesAsync(cancellationToken);
                dbContext.ApprovalRequests.Add(new ApprovalRequest
                {
                    SubmittedBy = user.Id, ExpertId = expert.Id, Kind = "expert", Status = "pending",
                    Note = "New expert account", SubmittedAt = DateTime.UtcNow
                });
            }
            else if (model.Role == "company")
            {
                var company = new Company
                {
                    Name = model.CompanyName!.Trim(), ContactEmail = email, Industry = model.Industry?.Trim(),
                    City = model.City?.Trim(), Status = "pending", CreatedAt = DateTime.UtcNow
                };
                dbContext.Companies.Add(company);
                await dbContext.SaveChangesAsync(cancellationToken);
                user.CompanyId = company.Id;
                dbContext.CompanyMembers.Add(new CompanyMember
                {
                    CompanyId = company.Id, UserId = user.Id, Name = user.Name, Email = email,
                    JobTitle = "Company administrator", IsAdmin = true
                });
                dbContext.ApprovalRequests.Add(new ApprovalRequest
                {
                    SubmittedBy = user.Id, CompanyId = company.Id, Kind = "company", Status = "pending",
                    Note = "New company account", SubmittedAt = DateTime.UtcNow
                });
            }

            if (model.Role == "user")
            {
                // Link member accounts to any verified company that invited this email.
                var invitations = await dbContext.CompanyMembers.Where(item => item.Email == email && item.UserId == null &&
                        dbContext.Companies.Any(company => company.Id == item.CompanyId && company.Status == "approved"))
                    .ToListAsync(cancellationToken);
                foreach (var invitation in invitations) invitation.UserId = user.Id;
            }
            dbContext.UserPreferences.Add(new UserPreference { UserId = user.Id });
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsUniqueEmailViolation(exception))
        {
            // The unique email index is the final guard against concurrent duplicate registrations.
            return ShowRegisterError(model, "We couldn't create an account with those details. Check the email or sign in.");
        }
        catch (Exception exception) when (exception is SqlException or DbUpdateException)
        {
            logger.LogError(exception, "SQL Server was unavailable during account registration.");
            return ShowRegisterError(model, "We can't reach the NEXUS database right now. Please try again in a moment.");
        }

        if (model.Role is "expert" or "owner" or "company")
        {
            try
            {
                await verificationDocuments.SubmitAsync(registeredUser!.Id, new SubmitVerificationRequest
                {
                    DocumentType = model.VerificationDocumentType ?? "",
                    DocumentTypes = model.VerificationDocumentTypes,
                    Files = model.VerificationFiles,
                    PortfolioUrl = portfolioUrl
                }, cancellationToken);
            }
            catch (Exception exception) when (exception is InvalidOperationException or DbUpdateException or SqlException or IOException)
            {
                logger.LogError(exception, "Verification documents could not be attached to a new {Role} account.", model.Role);
                TempData["AuthSuccess"] = "Your account was created. Sign in and upload your verification documents from your dashboard.";
                return RedirectToAction(nameof(Login), new { role = model.Role });
            }
        }

        TempData["AuthSuccess"] = model.Role == "user"
            ? "Your account is ready. Please sign in."
            : "Your account and verification evidence were submitted. Sign in while NEXUS reviews your application.";
        return RedirectToAction(nameof(Login), new { role = model.Role });
    }

    [HttpGet]
    public IActionResult Login(string? next = null, string? role = null, string? returnUrl = null)
    {
        next ??= returnUrl;
        if (User.Identity?.IsAuthenticated == true && (!ValidRole(role) || User.IsInRole(role!)))
            return RedirectToAction(nameof(Continue), new { next = SafeNext(next) });
        SetAuthPageState(ValidRole(role) ? role : "user", null, null, SafeNext(next), null);
        ViewData["AuthSuccess"] = TempData["AuthSuccess"]?.ToString();
        return Content(AuthPageHtml("login.html"), "text/html");
    }

    [HttpPost, ValidateAntiForgeryToken, Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("auth")]
    public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl, CancellationToken cancellationToken)
    {
        SetAuthPageState(model.Role, model.Email, null, SafeNext(returnUrl), null);
        if (!ModelState.IsValid)
        {
            ViewData["Next"] = SafeNext(returnUrl);
            return ShowLoginError(model, SafeNext(returnUrl), "Enter a valid email address and password.");
        }

        // Authentication checks the stored password hash and the account's actual role.
        var email = model.Email.Trim().ToLowerInvariant();
        User? user;
        try
        {
            user = await dbContext.Users.SingleOrDefaultAsync(
                item => item.Email == email, cancellationToken);
        }
        catch (SqlException exception)
        {
            logger.LogError(exception, "SQL Server was unavailable during a sign-in lookup.");
            return ShowLoginError(model, SafeNext(returnUrl), "We can't reach the NEXUS database right now. Please try again in a moment.");
        }
        var passwordResult = passwordHasher.VerifyHashedPassword(user ?? DummyUser,
            user?.PasswordHash ?? DummyPasswordHash, model.Password);
        if (loginThrottle.Blocked(email) || user is null || user.Status != "active" || passwordResult == PasswordVerificationResult.Failed)
        {
            loginThrottle.Failed(email);
            return ShowLoginError(model, SafeNext(returnUrl), "Unable to sign in with these details. Check your email and password, or try again later.");
        }
        loginThrottle.Succeeded(email);
        // Sign-in tabs are explicit role boundaries, not a way to re-label an account.
        // Verify the password first so the mismatch cannot reveal whether an email exists.
        if (!string.Equals(model.Role, user.Role, StringComparison.Ordinal))
            return ShowLoginError(model, SafeNext(returnUrl), "This account belongs to a different role. Select its correct account type.");
        // The persisted role, never the posted role, is used for the authenticated claim.
        if (passwordResult == PasswordVerificationResult.SuccessRehashNeeded)
        {
            // Refresh older password hashes after a successful sign-in.
            user.PasswordHash = passwordHasher.HashPassword(user, model.Password);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.Name),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, user.Role),
            new("nexus_security_stamp", user.SecurityStamp)
        };
        if (user.CompanyId.HasValue)
            claims.Add(new Claim("company_id", user.CompanyId.Value.ToString()));
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await browserPush.RevokePreviousAccountAsync(HttpContext, user.Id, cancellationToken);
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity), new AuthenticationProperties { IsPersistent = model.RememberMe });

        var next = SafeNext(returnUrl);
        return RedirectToAction(nameof(Continue), new { next });
    }

    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult ForgotPassword(string? role = null)
    {
        return AuthModePage("forgot", role: ValidRole(role) ? role : "user");
    }

    [HttpPost, ValidateAntiForgeryToken, Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("auth")]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        if (!ModelState.IsValid)
            return AuthModePage("forgot", model.Email, "Enter a valid email address.", role: ValidRole(model.Role) ? model.Role : "user");

        var email = model.Email.Trim().ToLowerInvariant();
        try
        {
            var user = await dbContext.Users.SingleOrDefaultAsync(item => item.Email == email && item.Status == "active", cancellationToken);
            if (user is not null)
            {
                var now = DateTime.UtcNow;
                var recentlyRequested = await dbContext.PasswordResetTokens.AnyAsync(
                    item => item.UserId == user.Id && item.CreatedAt > now.AddMinutes(-2), cancellationToken);
                if (!recentlyRequested)
                {
                    var rawToken = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
                    await dbContext.PasswordResetTokens.Where(item => item.UserId == user.Id && item.UsedAt == null)
                        .ExecuteUpdateAsync(update => update.SetProperty(item => item.UsedAt, now), cancellationToken);
                    var resetToken = new PasswordResetToken
                    {
                        UserId = user.Id,
                        TokenHash = HashResetToken(rawToken),
                        CreatedAt = now,
                        ExpiresAt = now.AddMinutes(2)
                    };
                    dbContext.PasswordResetTokens.Add(resetToken);
                    await dbContext.SaveChangesAsync(cancellationToken);

                    try
                    {
                        var publicBaseUrl = configuration["Smtp:PublicBaseUrl"];
                        if (!Uri.TryCreate(publicBaseUrl, UriKind.Absolute, out var baseUri) || baseUri.Scheme != Uri.UriSchemeHttps ||
                            !string.IsNullOrEmpty(baseUri.UserInfo) || !string.IsNullOrEmpty(baseUri.Query) || !string.IsNullOrEmpty(baseUri.Fragment))
                            throw new InvalidOperationException("Set Smtp:PublicBaseUrl to the HTTPS address of this site.");
                        var resetUrl = new Uri(baseUri,
                            $"/Users/Account/ResetPassword?email={Uri.EscapeDataString(email)}&token={Uri.EscapeDataString(rawToken)}").ToString();
                        await emailSender.SendPasswordResetAsync(email, resetUrl, cancellationToken);
                    }
                    catch (Exception exception) when (exception is not OperationCanceledException)
                    {
                        logger.LogWarning(exception, "Password reset email delivery failed. Check SMTP configuration, authentication and connectivity.");
                        dbContext.PasswordResetTokens.Remove(resetToken);
                        await dbContext.SaveChangesAsync(cancellationToken);
                    }
                }
            }
        }
        catch (SqlException exception)
        {
            logger.LogError(exception, "SQL Server was unavailable during a password reset request.");
            return AuthModePage("forgot", email, "We can't reach the NEXUS database right now. Please try again in a moment.", role: ValidRole(model.Role) ? model.Role : "user");
        }

        // Keep the response identical for known and unknown email addresses.
        return AuthModePage("forgot", email, success: "If an active account uses this email, you’ll receive a password reset link. Check your inbox and Spam folder.", role: ValidRole(model.Role) ? model.Role : "user");
    }

    [HttpGet, Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("auth")]
    public async Task<IActionResult> ResetPassword(string? email, string? token, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(token) || token.Length > 100)
            return AuthModePage("reset", error: "This reset link is invalid or has expired. Request a new one.");
        try
        {
            var emailValue = email.Trim().ToLowerInvariant();
            var tokenHash = HashResetToken(token);
            var role = await (from reset in dbContext.PasswordResetTokens.AsNoTracking()
                               join user in dbContext.Users.AsNoTracking() on reset.UserId equals user.Id
                               where reset.TokenHash == tokenHash && reset.ExpiresAt > DateTime.UtcNow && reset.UsedAt == null &&
                                     user.Email == emailValue && user.Status == "active"
                               select user.Role).SingleOrDefaultAsync(cancellationToken);
            if (role is null) return AuthModePage("reset", error: "This reset link is invalid or has expired. Request a new one.");
            return AuthModePage("reset", emailValue, resetToken: token, role: role);
        }
        catch (SqlException exception)
        {
            logger.LogError(exception, "SQL Server was unavailable while validating a password reset link.");
            return AuthModePage("reset", error: "We can't reach the NEXUS database right now. Please try again in a moment.");
        }
    }

    [HttpPost, ValidateAntiForgeryToken, Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("auth")]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        if (!ModelState.IsValid)
            return AuthModePage("reset", model.Email, "Check your new password and try again.", model.Token, role: model.Role);

        try
        {
            await using var transaction = await dbContext.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
            var now = DateTime.UtcNow;
            var tokenHash = HashResetToken(model.Token);
            var reset = await dbContext.PasswordResetTokens.SingleOrDefaultAsync(
                item => item.TokenHash == tokenHash && item.ExpiresAt > now && item.UsedAt == null, cancellationToken);
            var email = model.Email.Trim().ToLowerInvariant();
            var user = reset is null ? null : await dbContext.Users.SingleOrDefaultAsync(
                item => item.Id == reset.UserId && item.Email == email && item.Status == "active", cancellationToken);
            if (reset is null || user is null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return AuthModePage("reset", email, "This reset link is invalid or has expired. Request a new one.", role: model.Role);
            }

            user.PasswordHash = passwordHasher.HashPassword(user, model.Password);
            user.SecurityStamp = Guid.NewGuid().ToString("N");
            reset.UsedAt = now;
            await dbContext.PasswordResetTokens.Where(item => item.UserId == user.Id && item.Id != reset.Id && item.UsedAt == null)
                .ExecuteUpdateAsync(update => update.SetProperty(item => item.UsedAt, now), cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            TempData["AuthSuccess"] = "Your password has been changed. Please sign in with your new password.";
            return RedirectToAction(nameof(Login), new { role = user.Role });
        }
        catch (Exception exception) when (exception is SqlException or DbUpdateException)
        {
            logger.LogError(exception, "SQL Server was unavailable while resetting a password.");
            return AuthModePage("reset", model.Email, "We can't change your password right now. Please try again in a moment.", model.Token, role: model.Role);
        }
    }

    [Authorize]
    [HttpGet]
    public IActionResult Continue(string? next)
    {
        var role = User.FindFirstValue(ClaimTypes.Role) ?? "user";
        var home = role switch
        {
            "user" => "/Users/Dashboard",
            "expert" => "/Experts/Dashboard",
            "owner" => "/Owners/Dashboard",
            "company" => "/Companies/Dashboard",
            "admin" => "/Admin/Dashboard",
            _ => "/"
        };
        var destination=SafeNext(next);
        var targetRole=Regex.Match(destination??"",@"^/pages/(user|expert|owner|company|admin)-",RegexOptions.IgnoreCase);
        if(targetRole.Success&&targetRole.Groups[1].Value!=role)destination=null;
        if (destination?.StartsWith("/Users/Services", StringComparison.OrdinalIgnoreCase) == true && role != "user") destination = null;
        ViewData["Next"] = destination ?? home;
        ViewData["SessionRole"] = role;
        ViewData["SessionName"] = User.Identity?.Name ?? string.Empty;
        ViewData["SessionEmail"] = User.FindFirstValue(ClaimTypes.Email) ?? string.Empty;
        return View("Continue");
    }

    [Authorize]
    [HttpGet]
    public IActionResult Logout() => View("Logout");

    private IActionResult ShowLoginError(LoginViewModel model, string? next = null, string message = "Email or password is incorrect.")
    {
        SetAuthPageState(model.Role, model.Email, null, next, null);
        ViewData["AuthError"] = message;
        return Content(AuthPageHtml("login.html"), "text/html");
    }

    private IActionResult ShowRegisterError(RegisterViewModel model, string message)
    {
        SetAuthPageState(model.Role, model.Email, model.Name, null, model.City);
        ViewData["AuthError"] = message;
        return Content(AuthPageHtml("register.html"), "text/html");
    }

    private ContentResult AuthModePage(string mode, string? email = null, string? error = null, string? resetToken = null, string? success = null, string? role = null)
    {
        SetAuthPageState(ValidRole(role) ? role : "user", email, null, null, null);
        ViewData["AuthError"] = error;
        ViewData["AuthSuccess"] = success;
        ViewData["AuthMode"] = mode;
        ViewData["ResetToken"] = resetToken ?? string.Empty;
        return Content(AuthPageHtml("login.html"), "text/html");
    }

    private void SetAuthPageState(string? role, string? email, string? name, string? next, string? city)
    {
        ViewData["Role"] = ValidRole(role) ? role : "user";
        ViewData["Email"] = email ?? string.Empty;
        ViewData["Name"] = name ?? string.Empty;
        ViewData["Next"] = next ?? string.Empty;
        ViewData["City"] = city ?? string.Empty;
    }

    // Serve the established static page markup through MVC so it can carry an antiforgery token
    // and server-side feedback without changing its visual design.
    [NonAction]
    public string AuthPageHtml(string file)
    {
        var path = Path.Combine(environment.WebRootPath, "pages", file);
        var html = System.IO.File.ReadAllText(path);
        var tokens = antiforgery.GetAndStoreTokens(HttpContext);
        var state = $"<div id=\"authServerState\" hidden data-clear-session=\"true\" data-error=\"{HtmlEncoder.Default.Encode(ViewData["AuthError"]?.ToString() ?? string.Empty)}\" data-success=\"{HtmlEncoder.Default.Encode(ViewData["AuthSuccess"]?.ToString() ?? string.Empty)}\" data-role=\"{HtmlEncoder.Default.Encode(ViewData["Role"]?.ToString() ?? "user")}\" data-email=\"{HtmlEncoder.Default.Encode(ViewData["Email"]?.ToString() ?? string.Empty)}\" data-name=\"{HtmlEncoder.Default.Encode(ViewData["Name"]?.ToString() ?? string.Empty)}\" data-city=\"{HtmlEncoder.Default.Encode(ViewData["City"]?.ToString() ?? string.Empty)}\" data-title=\"{HtmlEncoder.Default.Encode(ViewData["Title"]?.ToString() ?? string.Empty)}\" data-company=\"{HtmlEncoder.Default.Encode(ViewData["CompanyName"]?.ToString() ?? string.Empty)}\" data-industry=\"{HtmlEncoder.Default.Encode(ViewData["Industry"]?.ToString() ?? string.Empty)}\" data-reset-token=\"{HtmlEncoder.Default.Encode(ViewData["ResetToken"]?.ToString() ?? string.Empty)}\" data-next=\"{HtmlEncoder.Default.Encode(ViewData["Next"]?.ToString() ?? string.Empty)}\"><input type=\"hidden\" name=\"__RequestVerificationToken\" value=\"{HtmlEncoder.Default.Encode(tokens.RequestToken ?? string.Empty)}\"></div>";
        html = html.Replace("<div id=\"nx-navbar\"", state + "<script>try{sessionStorage.removeItem('nx_store_session')}catch{}</script><div id=\"nx-navbar\"", StringComparison.Ordinal);
        html = html.Replace("../", "/", StringComparison.Ordinal)
            .Replace("data-root=\"/\"", "data-root=\"/\"", StringComparison.Ordinal);
        if (string.Equals(file, "login.html", StringComparison.OrdinalIgnoreCase) &&
            ViewData["AuthMode"]?.ToString() is string authFlow && authFlow is "forgot" or "reset")
            html = html.Replace("data-auth-page=\"login\"", $"data-auth-page=\"login\" data-auth-flow=\"{authFlow}\"", StringComparison.Ordinal);
        html = Regex.Replace(html, "<p class=\"demo-note\">.*?</p>", "<p class=\"demo-note\"><svg class=\"i\"><use href=\"#i-shield\" /></svg> Your account is protected and stored securely in the NEXUS database.</p>", RegexOptions.Singleline);
        return html;
    }

    private static bool ValidRole(string? role) => role is "user" or "expert" or "owner" or "company" or "admin";

    private static string RoleLabel(string role) => role switch
    {
        "expert" => "expert",
        "owner" => "space owner",
        "company" => "company",
        "admin" => "admin",
        _ => "member"
    };

    private static bool IsUniqueEmailViolation(DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: 2601 or 2627 };

    private static string HashResetToken(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token))).ToLowerInvariant();

    private static string? SafeNext(string? next)
    {
        if (string.IsNullOrWhiteSpace(next) || next.Any(char.IsControl) || next.Contains('\\')) return null;
        var path = next.Split('?', '#')[0];
        if (new[] { "/", "/Home/Index", "/Home/Experts", "/Home/Services", "/Home/About", "/Home/Contact", "/Home/Legal", "/Spaces/Spaces", "/Spaces/Spaces/Details", "/Users/Services" }.Contains(path, StringComparer.OrdinalIgnoreCase)) return next;
        if (next.StartsWith("/pages/", StringComparison.OrdinalIgnoreCase) && !next.StartsWith("//", StringComparison.Ordinal))
            return next;
        if (!next.Contains('/') && System.Text.RegularExpressions.Regex.IsMatch(next, @"^[a-z0-9-]+\.html(?:\?[\w=&%.,:+-]*)?$", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            return "/pages/" + next;
        return null;
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> LogoutConfirmed()
    {
        if (int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
        {
            try { await browserPush.DisableAsync(HttpContext, userId, HttpContext.RequestAborted); }
            catch (Exception ex) when (ex is SqlException or DbUpdateException)
            { logger.LogWarning("Browser notification revocation failed during sign-out ({ErrorType}).", ex.GetType().Name); }
        }
        // Remove the authentication cookie when the member signs out.
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        Response.Cookies.Delete("Nexus.Chat.Guest", new CookieOptions { Path = "/", Secure = true, SameSite = SameSiteMode.Lax });
        return Redirect("/Users/Account/Login");
    }

    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult Denied(string? returnUrl = null)
    {
        // An old tab can still point to another portal after switching accounts.
        // Redirect only known dashboard entry routes, never protected records or arbitrary URLs.
        if (User.Identity?.IsAuthenticated == true && User.IsInRole("user") &&
            !string.IsNullOrEmpty(returnUrl) && returnUrl.Length <= 512 &&
            Regex.IsMatch(returnUrl.Split('?', 2)[0].TrimEnd('/'),
                @"^(?:/(?:Experts|Owners|Companies|Admin)/Dashboard|/pages/(?:expert|owner|company|admin)-dashboard\.html)$", RegexOptions.IgnoreCase))
            return RedirectToAction("Index", "Dashboard", new { area = "Users" });

        // A legacy report bookmark may be open under the owner account. Only switch
        // to its own protected report. Never accept the supplied URL as a destination.
        if (User.Identity?.IsAuthenticated == true && User.IsInRole("owner") &&
            !string.IsNullOrEmpty(returnUrl) && returnUrl.Length <= 512)
        {
            var delimiter = returnUrl.IndexOf('?');
            var path = (delimiter >= 0 ? returnUrl[..delimiter] : returnUrl).TrimEnd('/');
            if (path.Equals("/Admin/Financials/Report", StringComparison.OrdinalIgnoreCase) ||
                path.Equals("/Admin/Financials/ReportExcel", StringComparison.OrdinalIgnoreCase))
            {
                var values = delimiter >= 0 ? QueryHelpers.ParseQuery(returnUrl[delimiter..]) : null;
                var days = values != null && values.TryGetValue("days", out var range) &&
                    range.Count == 1 && int.TryParse(range[0], out var parsed) && parsed is 7 or 30 or 90 ? parsed : 30;
                return RedirectToAction("Index", "Reports", new { area = "Owners", days });
            }
        }
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return View();
    }
}
