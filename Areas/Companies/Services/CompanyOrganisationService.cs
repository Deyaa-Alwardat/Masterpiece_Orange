using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Companies.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;
using NEXUS_Masterpiece_Orange.Core.Entities.Payments;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Companies.Services;

public sealed class CompanyOrganisationService(NexusDbContext db, CompanyBookingService accounts, IDataProtectionProvider protection, NEXUS_Masterpiece_Orange.Areas.Payments.Services.SimulatedPaymentService simulation, IConfiguration configuration, NEXUS_Masterpiece_Orange.Areas.Payments.Services.CompanyPayPalSandboxService paypal)
{
    private bool DemoEnabled => simulation.Enabled && configuration.GetValue("CompanyPayments:DemoEnabled", false);
    private readonly IDataProtector tokens=protection.CreateProtector("Nexus.CompanyInvoiceReview.v1");
    private IQueryable<int> Allowed(int actor,string stamp)=>db.Users.Where(user=>user.Id==actor&&user.Role=="company"&&user.Status=="active"&&user.SecurityStamp==stamp&&db.Companies.Any(company=>company.Id==user.CompanyId&&company.Status=="approved")).Select(user=>user.CompanyId!.Value);
    public async Task<CompanyOrganisationPage?> LoadAsync(int actor,string stamp,bool team,int page,CancellationToken ct)
    {
        var account=await accounts.AccessAsync(actor,stamp,ct);if(account is null)return null;
        var model=new CompanyOrganisationPage{Account=account,Page=Math.Max(1,page)};if(!account.CanBook)return model;
        var allowed=Allowed(actor,stamp).Where(id=>id==account.CompanyId);
        model.IsAdmin=await db.CompanyMembers.AnyAsync(member=>allowed.Contains(member.CompanyId)&&member.UserId==actor&&member.IsAdmin,ct);
        if(team){var rows=db.CompanyMembers.AsNoTracking().Where(member=>allowed.Contains(member.CompanyId));model.Total=await rows.CountAsync(ct);model.Page=Math.Min(model.Page,model.Pages);model.Members=await rows.OrderByDescending(member=>member.IsAdmin).ThenBy(member=>member.Name).ThenBy(member=>member.Id).Skip((model.Page-1)*8).Take(8).ToListAsync(ct);}
        else{var rows=db.CompanyInvoices.AsNoTracking().Where(invoice=>allowed.Contains(invoice.CompanyId));model.Total=await rows.CountAsync(ct);model.Page=Math.Min(model.Page,model.Pages);model.Invoices=await rows.OrderByDescending(invoice=>invoice.CreatedAt).ThenByDescending(invoice=>invoice.Id).Skip((model.Page-1)*8).Take(8).ToListAsync(ct);}
        return model;
    }
    public async Task<CompanyOrganisationPage?> InvoiceAsync(int actor,string stamp,int id,CancellationToken ct)
    {
        var model=await LoadAsync(actor,stamp,false,1,ct);if(model?.Account.CanBook!=true)return null;
        model.Invoice=await db.CompanyInvoices.AsNoTracking().SingleOrDefaultAsync(invoice=>invoice.Id==id&&Allowed(actor,stamp).Contains(invoice.CompanyId),ct);if(model.Invoice is null)return null;
        model.Lines=await db.CompanyInvoiceLines.AsNoTracking().Where(line=>line.InvoiceId==id&&Allowed(actor,stamp).Contains(model.Invoice.CompanyId)).OrderBy(line=>line.Id).ToListAsync(ct);
        var bookIds=model.Lines.Where(l=>l.BookingId.HasValue).Select(l=>l.BookingId).ToArray();
        var sessionIds=model.Lines.Where(l=>l.ConsultationId.HasValue).Select(l=>l.ConsultationId).ToArray();
        model.PromotionDiscount=await db.OfferUses.AsNoTracking().Where(u=>u.CompanyId==model.Invoice.CompanyId&&u.Status=="used"&&((u.BookingId.HasValue&&bookIds.Contains(u.BookingId))||(u.ConsultationId.HasValue&&sessionIds.Contains(u.ConsultationId)))).SumAsync(u=>(decimal?)u.DiscountAmount,ct)??0m;
        model.Attempts=await db.PaymentAttempts.AsNoTracking().Where(attempt=>attempt.InvoiceId==id&&Allowed(actor,stamp).Contains(model.Invoice.CompanyId)).OrderByDescending(attempt=>attempt.Id).Take(10).Select(attempt=>new InvoiceReferenceRow(attempt.Id,attempt.ExternalPaymentId??"",attempt.Amount,attempt.Status)).ToListAsync(ct);
        if(model.IsAdmin&&model.Invoice.Currency=="JOD"&&model.Invoice.Total>0&&model.Invoice.Status is "issued" or "overdue"&&!model.Attempts.Any(attempt=>attempt.Status=="pending"))
            model.Token=tokens.Protect(JsonSerializer.Serialize(new Snapshot(actor,stamp,model.Invoice.CompanyId,id,State(model.Invoice,model.Lines),Guid.NewGuid(),DateTime.UtcNow.AddMinutes(5))));
        model.DemoPaymentsEnabled = model.Token is not null && DemoEnabled;
        model.PayPalSandboxReady = model.Token is not null && await paypal.CanStartAsync(id, ct);
        if (paypal.Enabled)
        {
            var checkout = await db.Set<PayPalPayment>().AsNoTracking()
                .Where(p => p.CompanyInvoiceId == id && (p.Status == "pending" || p.Status == "review"))
                .Select(p => new { p.Id, p.UserId, p.SecurityStamp })
                .SingleOrDefaultAsync(ct);
            model.PayPalInProgress = checkout is not null;
            if (model.IsAdmin && checkout is not null && checkout.UserId == actor && checkout.SecurityStamp == stamp)
                model.OpenPayPalCheckoutId = checkout.Id;
        }
        return model;
    }
    private async Task<int> RequireAdminAsync(int actor,string stamp,CancellationToken ct)
    {
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.users WITH (UPDLOCK,HOLDLOCK) WHERE id={actor}",ct);
        var company=await Allowed(actor,stamp).Select(id=>(int?)id).SingleOrDefaultAsync(ct);if(company is null)throw new UnauthorizedAccessException();
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.companies WITH (UPDLOCK,HOLDLOCK) WHERE id={company.Value}",ct);
        if(!await Allowed(actor,stamp).AnyAsync(id=>id==company.Value,ct)||!await db.CompanyMembers.AnyAsync(member=>member.CompanyId==company&&member.UserId==actor&&member.IsAdmin,ct))throw new UnauthorizedAccessException();
        return company.Value;
    }
    public async Task AddContactAsync(int actor,string stamp,CompanyContactDraft form,CancellationToken ct)
    {
        Validator.ValidateObject(form,new ValidationContext(form),true);await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var company=await RequireAdminAsync(actor,stamp,ct);
        var email=form.Email.Trim().ToLowerInvariant();var existing=await db.CompanyMembers.SingleOrDefaultAsync(member=>member.CompanyId==company&&member.Email==email,ct);
        if(existing is not null){if(existing.Name!=form.Name.Trim()||existing.JobTitle!=Clean(form.JobTitle))throw new InvalidOperationException("This email is already in the team contacts.");await tx.CommitAsync(ct);return;}
        db.CompanyMembers.Add(new CompanyMember{CompanyId=company,Name=form.Name.Trim(),Email=email,JobTitle=Clean(form.JobTitle)});db.AuditLog.Add(new AuditLog{ActorId=actor,Action="company_contact_added",Detail=$"Contact added to company {company}."});await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }
    public async Task<bool> RemoveContactAsync(int actor,string stamp,int id,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var company=await RequireAdminAsync(actor,stamp,ct);
        var member=await db.CompanyMembers.SingleOrDefaultAsync(member=>member.Id==id&&member.CompanyId==company&&!member.IsAdmin&&member.UserId!=actor,ct);if(member is null)return false;
        db.CompanyMembers.Remove(member);db.AuditLog.Add(new AuditLog{ActorId=actor,Action="company_contact_removed",Detail=$"Contact {id} removed from company {company}."});await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return true;
    }
    public async Task SubmitReferenceAsync(int actor,string stamp,CompanyTransferDraft form,CancellationToken ct)
    {
        Validator.ValidateObject(form,new ValidationContext(form),true);Snapshot snapshot;
        try{snapshot=JsonSerializer.Deserialize<Snapshot>(tokens.Unprotect(form.Token))??throw new CryptographicException();}catch(Exception ex)when(ex is CryptographicException or ArgumentException or JsonException){throw new DbUpdateConcurrencyException();}
        if(snapshot.Actor!=actor||snapshot.Stamp!=stamp||snapshot.Invoice!=form.Id||snapshot.Expires<=DateTime.UtcNow)throw new DbUpdateConcurrencyException();
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var company=await RequireAdminAsync(actor,stamp,ct);if(company!=snapshot.Company)throw new UnauthorizedAccessException();
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.company_invoices WITH (UPDLOCK,HOLDLOCK) WHERE id={form.Id}",ct);
        var invoice=await db.CompanyInvoices.SingleOrDefaultAsync(invoice=>invoice.Id==form.Id&&invoice.CompanyId==company,ct);if(invoice is null)throw new UnauthorizedAccessException();
        var demoMethod = form.DemoMethod;
        if (demoMethod is not null && (!DemoEnabled || demoMethod != "cliq"))
            throw new InvalidOperationException("Company payment simulation is unavailable.");
        if (demoMethod is null && string.IsNullOrWhiteSpace(form.Reference))
            throw new ValidationException("Enter a payment reference.");
        var reference = demoMethod is null ? form.Reference!.Trim().ToUpperInvariant()
            : $"DEMO-{demoMethod.ToUpperInvariant()}-{invoice.Id}-{snapshot.Request.ToString("N")[..8].ToUpperInvariant()}";
        var key=Hash($"{actor}:{form.Id}:{snapshot.Request}");var existing=await db.PaymentAttempts.SingleOrDefaultAsync(attempt=>attempt.IdempotencyKey==key,ct);
        if(existing is not null){if(existing.UserId!=actor||existing.InvoiceId!=form.Id||existing.ExternalPaymentId!=reference)throw new DbUpdateConcurrencyException();await tx.CommitAsync(ct);return;}
        var lines=await db.CompanyInvoiceLines.Where(line=>line.InvoiceId==form.Id).OrderBy(line=>line.Id).ToListAsync(ct);
        if(snapshot.Expires<=DateTime.UtcNow||State(invoice,lines)!=snapshot.Hash||invoice.Status is not("issued" or "overdue")||invoice.Total<=0||invoice.Currency!="JOD")throw new DbUpdateConcurrencyException();
        if(await db.PaymentAttempts.AnyAsync(attempt=>attempt.InvoiceId==form.Id&&attempt.Status=="pending",ct))throw new InvalidOperationException("A reference for this invoice is already awaiting administrator review.");
        db.PaymentAttempts.Add(new PaymentAttempt{UserId=actor,InvoiceId=invoice.Id,Provider="bank_transfer",ExternalPaymentId=reference,IdempotencyKey=key,Amount=invoice.Total,Currency=invoice.Currency,CreatedAt=DateTime.UtcNow,UpdatedAt=DateTime.UtcNow});
        db.AuditLog.Add(new AuditLog{ActorId=actor,Action=demoMethod is null?"company_reference_submitted":"company_demo_reference_submitted",Detail=demoMethod is null?$"Payment reference submitted for invoice {invoice.Id}.":$"Simulated {demoMethod} reference submitted for invoice {invoice.Id}."});await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }
    private static string? Clean(string? value)=>string.IsNullOrWhiteSpace(value)?null:value.Trim();
    private static string Hash(string value)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
    private static string State(CompanyInvoice invoice,IEnumerable<CompanyInvoiceLine> lines)=>Hash(JsonSerializer.Serialize(new{invoice.Id,invoice.CompanyId,invoice.InvoiceNumber,invoice.Total,invoice.Currency,invoice.Status,invoice.PeriodStart,invoice.PeriodEnd,Lines=lines.Select(line=>new{line.Id,line.Amount,line.Description,line.BookingId,line.ConsultationId,line.SubscriptionId})}));
    private sealed record Snapshot(int Actor,string Stamp,int Company,int Invoice,string Hash,Guid Request,DateTime Expires);
}
