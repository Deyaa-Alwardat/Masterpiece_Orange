using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Core.Entities.AI;
using NEXUS_Masterpiece_Orange.Core.Entities.Payments;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Core.Entities.Spaces;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Data;

// Predictable names and realistic relationships; passwords are generated, never hard-coded.
public sealed class DevelopmentDataSeeder(NexusDbContext db)
{
    public sealed record Account(string Name, string Role, string Email, string Password, string Scenario);

    public async Task<List<Account>> SeedAsync(CancellationToken ct)
    {
        if (await db.Users.AnyAsync(ct)) throw new InvalidOperationException("Seed requires an empty development dataset.");
        var now = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(now, TimeZoneInfo.FindSystemTimeZoneById("Asia/Amman")));
        var accounts = new List<Account>();
        User Person(string name, string role, string email, string scenario, string status = "active")
        {
            var password = "Nexus!" + Convert.ToHexString(RandomNumberGenerator.GetBytes(10)) + "a7";
            var user = new User { Name = name, Role = role, Email = email, City = "Amman", Status = status, Bio = "Development account: " + scenario, CreatedAt = now.AddDays(-20) };
            user.PasswordHash = new PasswordHasher<User>().HashPassword(user, password);
            db.Users.Add(user);
            accounts.Add(new(name, role, email, password, scenario));
            return user;
        }

        var member = Person("Lina Haddad - Member", "user", "member.lina@example.test", "Member with bookings, sessions, wallet, messages and reviews");
        var newcomer = Person("Yousef Saleh - New Member", "user", "member.yousef@example.test", "Empty account for first booking and empty states");
        var owner = Person("Omar Nasser - Space Owner", "owner", "owner.omar@example.test", "Owner of the Amman and Irbid spaces");
        var expertUser = Person("Sara Khalil - Expert", "expert", "expert.sara@example.test", "Approved software and database consultant");
        var companyUser = Person("Nour Mansour - Company Admin", "company", "company.nour@example.test", "Administrator of Horizon Technology");
        var admin = Person("Rana Ahmad - Platform Admin", "admin", "admin.rana@example.test", "Platform administration and pending approvals");
        Person("Samer Ali - Suspended Member", "user", "suspended.samer@example.test", "Sign-in must be rejected for a suspended account", "suspended");
        var pendingExpert = Person("Huda Zaid - Pending Expert", "expert", "pending.expert.huda@example.test", "Expert profile awaiting administrator approval");
        var pendingOwner = Person("Fadi Saleh - New Space Owner", "owner", "pending.owner.fadi@example.test", "Space awaiting administrator approval");
        await db.SaveChangesAsync(ct);
        foreach (var user in db.Users.Local)
            db.UserPreferences.Add(new() { UserId = user.Id, BookingAlerts = true, EmailNotifications = false, MarketingEmails = false });

        var company = new Company { Name = "Horizon Technology - Test Company", ContactEmail = companyUser.Email, Industry = "Technology", City = "Amman", SizeRange = "11-50", TaxId = "TEST-HORIZON-001", MonthlyBudget = 500, Status = "approved", CreatedAt = now.AddDays(-20) };
        db.Companies.Add(company);
        await db.SaveChangesAsync(ct);
        companyUser.CompanyId = company.Id;
        db.CompanyMembers.Add(new() { CompanyId = company.Id, UserId = companyUser.Id, Name = companyUser.Name, Email = companyUser.Email, JobTitle = "Office Manager", IsAdmin = true });
        db.CompanyMembers.Add(new() { CompanyId = company.Id, Name = "Adam Hassan - Team Member", Email = "team.adam@example.test", JobTitle = "Software Developer" });

        Space Workspace(string name, string city, string area, User host, bool instant, string status = "active")
        {
            var space = new Space { Name = name, City = city, Area = area, OwnerId = host.Id, Address = area + ", " + city + ", Jordan", OpeningHours = "09:00 - 18:00", DailyPrice = 12, HourlyPrice = 3, InstantApproval = instant, Status = status, Description = "Development workspace for booking and availability checks.", CreatedAt = now.AddDays(-15) };
            db.Spaces.Add(space);
            return space;
        }
        var amman = Workspace("Amman Innovation Hub - Instant Booking", "Amman", "Shmeisani", owner, true);
        var irbid = Workspace("Irbid Focus Space - Owner Approval", "Irbid", "University Street", owner, false);
        var pendingSpace = Workspace("Zarqa Creative Space - Pending Approval", "Zarqa", "New Zarqa", pendingOwner, false, "pending");
        await db.SaveChangesAsync(ct);
        Unit Seat(Space space, string code, string name, string kind = "desk", int capacity = 1, bool blocked = false)
        {
            var unit = new Unit { SpaceId = space.Id, Code = code, Name = name, UnitType = kind, Capacity = capacity, DailyPrice = kind == "desk" ? 12 : 30, HourlyPrice = kind == "desk" ? 3 : 8, Zone = "quiet", IsBlocked = blocked };
            db.Units.Add(unit); return unit;
        }
        var desk = Seat(amman, "AM-D01", "Window Desk 01");
        Seat(amman, "AM-D02", "Quiet Desk 02");
        Seat(amman, "AM-D03", "Maintenance Desk - Blocked", blocked: true);
        var room = Seat(amman, "AM-R01", "Team Meeting Room", "team", 6);
        var irbidDesk = Seat(irbid, "IR-D01", "Focus Desk 01");
        Seat(irbid, "IR-D02", "Focus Desk 02");
        Seat(irbid, "IR-R01", "Small Meeting Room", "team", 4);
        Seat(pendingSpace, "ZA-D01", "Creative Desk 01");
        var wifi = new Amenity { Code = "wifi", Label = "Fast Wi-Fi" };
        var quiet = new Amenity { Code = "quiet", Label = "Quiet working area" };
        var printing = new Service { Code = "printing", Name = "Document Printing", Kind = "addon" };
        db.Amenities.AddRange(wifi, quiet); db.Services.Add(printing);
        var software = new Skill { Name = "Software engineering" };
        var databases = new Skill { Name = "SQL and databases" };
        db.Skills.AddRange(software, databases);
        var expert = new Expert { UserId = expertUser.Id, HomeSpaceId = amman.Id, Title = "Software and Database Consultant", Bio = "Helps members design clear applications and SQL databases.", HourlyRate = 25, Status = "approved" };
        var awaitingExpert = new Expert { UserId = pendingExpert.Id, Title = "UX Design Consultant - Pending Approval", HourlyRate = 20, Status = "pending" };
        db.Experts.AddRange(expert, awaitingExpert);
        await db.SaveChangesAsync(ct);
        db.SpaceAmenities.AddRange(new() { SpaceId = amman.Id, AmenityId = wifi.Id }, new() { SpaceId = amman.Id, AmenityId = quiet.Id }, new() { SpaceId = irbid.Id, AmenityId = wifi.Id });
        db.SpaceServices.Add(new() { SpaceId = amman.Id, ServiceId = printing.Id, Price = 1 });
        db.ExpertSkills.AddRange(new() { ExpertId = expert.Id, SkillId = software.Id }, new() { ExpertId = expert.Id, SkillId = databases.Id });
        for (byte day = 0; day < 7; day++)
            db.ExpertAvailability.Add(new() { ExpertId = expert.Id, Weekday = day, StartTime = new(9, 0), EndTime = new(18, 0), Mode = "online" });
        db.ApprovalRequests.AddRange(
            new() { SubmittedBy = pendingExpert.Id, ExpertId = awaitingExpert.Id, Kind = "expert", Status = "pending", Note = "Review Huda's expert profile", SubmittedAt = now },
            new() { SubmittedBy = pendingOwner.Id, SpaceId = pendingSpace.Id, Kind = "space", Status = "pending", Note = "Review the new Zarqa workspace", SubmittedAt = now });

        Booking Reservation(User user, Space space, int days, string status, string payment, bool corporate = false)
        {
            var b = new Booking { UserId = user.Id, SpaceId = space.Id, CompanyId = corporate ? company.Id : null, Payer = corporate ? "company" : "user", BookedBy = user.Name, BookingDate = today.AddDays(days), DurationType = "daily", People = corporate ? 4 : 1, Status = status, BaseFee = corporate ? 30 : 12, ServiceFee = 1, OwnerCommission = corporate ? 3 : 1.2m, TotalFee = corporate ? 31 : 13, PaymentStatus = payment, PaymentMethod = corporate ? "invoice" : payment == "unpaid" ? null : "wallet", RequestId = Guid.NewGuid(), CreatedAt = now.AddDays(-10) };
            if (status != "pending") b.ApprovedAt = now.AddDays(-9);
            if (status == "approved") b.PayBy = now.AddHours(12);
            if (payment == "paid") b.PaidAt = now.AddDays(-8);
            db.Bookings.Add(b); return b;
        }
        var pendingBooking = Reservation(member, irbid, 2, "pending", "unpaid");
        var approvedBooking = Reservation(member, amman, 3, "approved", "unpaid");
        var confirmedBooking = Reservation(member, amman, 4, "confirmed", "paid");
        var completedBooking = Reservation(member, amman, -5, "completed", "paid");
        var cancelledBooking = Reservation(member, amman, -3, "cancelled", "refunded");
        var companyBooking = Reservation(companyUser, amman, 6, "confirmed", "invoiced", true);
        var companyPast = Reservation(companyUser, amman, -6, "completed", "paid", true);
        Consultation Session(User user, int days, string status, string payment, bool corporate = false)
        {
            var c = new Consultation { UserId = user.Id, ExpertId = expert.Id, CompanyId = corporate ? company.Id : null, Payer = corporate ? "company" : "user", BookedBy = user.Name, SessionDate = today.AddDays(days), SessionTime = new(11, 0), Mode = "online", Topic = status switch { "requested" => "Discuss a new project", "approved" => "Review the SQL schema", "completed" => "Completed database coaching", "cancelled" => "Cancelled planning session", _ => "Application architecture consultation" }, Status = status, BaseFee = 25, ServiceFee = 2, ExpertCommission = 2.5m, TotalFee = 27, PaymentStatus = payment, PaymentMethod = corporate ? "invoice" : payment == "unpaid" ? null : "wallet", CreatedAt = now.AddDays(-10) };
            if (status != "requested") c.ApprovedAt = now.AddDays(-9);
            if (status == "approved") c.PayBy = now.AddHours(12);
            if (payment == "paid") c.PaidAt = now.AddDays(-8);
            db.Consultations.Add(c); return c;
        }
        Session(member, 2, "requested", "unpaid");
        Session(member, 3, "approved", "unpaid");
        var confirmedSession = Session(member, 4, "confirmed", "paid");
        var completedSession = Session(member, -5, "completed", "paid");
        var cancelledSession = Session(member, -3, "cancelled", "refunded");
        var companySession = Session(companyUser, 6, "confirmed", "invoiced", true);
        await db.SaveChangesAsync(ct);
        foreach (var b in new[] { pendingBooking, approvedBooking, confirmedBooking, completedBooking, cancelledBooking, companyBooking, companyPast })
            db.BookingUnits.Add(new() { BookingId = b.Id, UnitId = b.SpaceId == irbid.Id ? irbidDesk.Id : b.CompanyId.HasValue ? room.Id : desk.Id });

        db.WalletTransactions.Add(new() { UserId = member.Id, Type = "topup", Amount = 200, Method = "wallet", Description = "Development opening balance - no real money", CreatedAt = now.AddDays(-12) });
        foreach (var b in new[] { confirmedBooking, completedBooking, cancelledBooking })
            db.WalletTransactions.Add(new() { UserId = member.Id, BookingId = b.Id, Type = "booking", Amount = -b.TotalFee, Method = "wallet", Description = "Development workspace payment", CreatedAt = now.AddDays(-8) });
        db.WalletTransactions.Add(new() { UserId = member.Id, BookingId = cancelledBooking.Id, Type = "refund", Amount = cancelledBooking.TotalFee, Method = "wallet", Description = "Development cancellation refund", CreatedAt = now.AddDays(-7) });
        foreach (var c in new[] { confirmedSession, completedSession, cancelledSession })
            db.WalletTransactions.Add(new() { UserId = member.Id, ConsultationId = c.Id, Type = "consultation", Amount = -c.TotalFee, Method = "wallet", Description = "Development expert payment", CreatedAt = now.AddDays(-8) });
        db.WalletTransactions.Add(new() { UserId = member.Id, ConsultationId = cancelledSession.Id, Type = "refund", Amount = cancelledSession.TotalFee, Method = "wallet", Description = "Development session refund", CreatedAt = now.AddDays(-7) });
        db.PointsLedger.AddRange(new() { UserId = member.Id, BookingId = completedBooking.Id, Points = 130, Reason = "earn", CreatedAt = now.AddDays(-4) }, new() { UserId = member.Id, ConsultationId = completedSession.Id, Points = 270, Reason = "earn", CreatedAt = now.AddDays(-4) });
        db.Reviews.AddRange(new() { AuthorId = member.Id, BookingId = completedBooking.Id, Rating = 5, Comment = "Quiet workspace with reliable Wi-Fi.", CreatedAt = now.AddDays(-4) }, new() { AuthorId = member.Id, ConsultationId = completedSession.Id, Rating = 5, Comment = "Sara explained the SQL relationships clearly.", CreatedAt = now.AddDays(-4) });
        amman.RatingAvg = 5; expert.RatingAvg = 5; expert.SessionsCount = 1;
        db.FavoriteSpaces.Add(new() { UserId = member.Id, SpaceId = irbid.Id });
        db.FavoriteExperts.Add(new() { UserId = member.Id, ExpertId = expert.Id });
        db.SupportTickets.Add(new() { UserId = member.Id, Category = "booking", Subject = "How do I change my booking?", Message = "Development support request for the upcoming reservation.", Status = "open", CreatedAt = now });
        var thread = new Conversation { SpaceId = amman.Id, Subject = "Lina and Omar - Workspace arrival", CreatedAt = now };
        db.Threads.Add(thread);
        var invoice = new CompanyInvoice { CompanyId = company.Id, InvoiceNumber = "TEST-HORIZON-OPEN-001", PeriodStart = today, PeriodEnd = today.AddDays(30), Total = 58, Status = "issued", IssuedAt = now, DueAt = now.AddDays(14), CreatedAt = now };
        var paidInvoice = new CompanyInvoice { CompanyId = company.Id, InvoiceNumber = "TEST-HORIZON-PAID-001", PeriodStart = today.AddDays(-30), PeriodEnd = today.AddDays(-1), Total = 31, Status = "paid", IssuedAt = now.AddDays(-9), PaidAt = now.AddDays(-8), CreatedAt = now.AddDays(-10) };
        db.CompanyInvoices.AddRange(invoice, paidInvoice);
        var meeting = new Meeting { CompanyId = company.Id, CreatedBy = companyUser.Id, Title = "Horizon Team - Weekly Planning", MeetingDate = today.AddDays(6), MeetingTime = new(10, 0), DurationMinutes = 60, Agenda = "Review the project milestones and assign next steps.", RoomCode = room.Code, CreatedAt = now };
        db.Meetings.Add(meeting);
        await db.SaveChangesAsync(ct);
        db.ThreadParticipants.AddRange(new() { ThreadId = thread.Id, UserId = member.Id }, new() { ThreadId = thread.Id, UserId = owner.Id });
        db.Messages.AddRange(new() { ThreadId = thread.Id, SenderId = member.Id, Body = "Hi Omar, is the window desk near a power socket?", SentAt = now.AddMinutes(-10) }, new() { ThreadId = thread.Id, SenderId = owner.Id, Body = "Hi Lina, yes. The socket is next to Window Desk 01.", SentAt = now.AddMinutes(-5) });
        db.CompanyInvoiceLines.AddRange(new() { InvoiceId = invoice.Id, BookingId = companyBooking.Id, Description = "Horizon team meeting room", Amount = 31 }, new() { InvoiceId = invoice.Id, ConsultationId = companySession.Id, Description = "Horizon architecture consultation", Amount = 27 }, new() { InvoiceId = paidInvoice.Id, BookingId = companyPast.Id, Description = "Completed team workspace booking", Amount = 31 });
        db.MeetingAttendees.Add(new() { MeetingId = meeting.Id, Email = "team.adam@example.test" });
        db.Notifications.Add(new() { UserId = member.Id, BookingId = approvedBooking.Id, Type = "approved", Title = "Your workspace booking is approved", Body = "Open My bookings to review and pay for your reservation.", CreatedAt = now });
        db.Notifications.Add(new() { UserId = owner.Id, BookingId = pendingBooking.Id, Type = "request", Title = "Lina requested a desk in Irbid", Body = "Review the pending booking request.", CreatedAt = now });
        await db.SaveChangesAsync(ct);
        await new LoyaltyCatalogSeeder(db).SeedAsync(ct);
        return accounts;
    }
}
