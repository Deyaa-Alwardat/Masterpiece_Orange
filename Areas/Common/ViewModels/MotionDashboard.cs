using System.Globalization;
using NEXUS_Masterpiece_Orange.Areas.Admin.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Companies.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Experts.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Owners.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Common.ViewModels;

public sealed record MotionLink(string Label, string Url, string Icon, string Description = "");
public sealed record MotionMetric(string Label, decimal? Value, string Unit, MotionLink Link);
public sealed record MotionPoint(string Label, decimal First, decimal Second = 0);
public sealed record MotionSlice(string Label, decimal Value);
public sealed record MotionRating(decimal? Average, int ReviewCount);
public sealed record MotionRow(string Title, string Detail, string Value, string Icon, string? Url = null, string Tone = "", bool OpensDetails = false);
public sealed record MotionFeature(string Title, string Subtitle, string Name, string Detail,
    string Stamp, string Status, MotionLink Link, string Photo);

public sealed record MotionDashboard(
    string Role, string Overview, string Heading, string Subtitle, MotionLink Primary,
    MotionLink[] Navigation, MotionMetric[] Metrics,
    string ChartTitle, string ChartSubtitle, string[] Series, MotionPoint[] Points,
    string RingTitle, string RingSubtitle, string RingUnit, MotionSlice[] Slices,
    MotionFeature Feature, string RowsTitle, string RowsSubtitle, MotionRow[] FirstRows, MotionRow[] SecondRows,
    MotionLink RowsLink, MotionLink[] QuickLinks, string? Endpoint = null, bool Discrete = false, int TeamSize = 0, MotionRow[]? Extra = null, MotionRating? Rating = null)
{
    private const string WorkspacePhoto = "/assets/about/empty-workspace.jpg";
    private const string ExpertPhoto = "/assets/about/expert-session.jpg";
    private const string TeamPhoto = "/assets/about/team-meeting.jpg";

    private static MotionLink Link(string label, string url, string icon, string description = "") => new(label, url, icon, description);
    private static MotionMetric Metric(string label, decimal? number, MotionLink target, string unit = "") => new(label, number, unit, target);
    private static string Date(DateOnly value) => value.ToString("ddd, dd MMM", CultureInfo.InvariantCulture);
    private static string Time(TimeOnly? value) => value?.ToString("HH:mm", CultureInfo.InvariantCulture) ?? "Full day";
    private static string Money(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture) + " JOD";
    private static string Count(int value) => value.ToString(CultureInfo.InvariantCulture);
    private static string LocalDate(DateTime value) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(value, DateTimeKind.Utc), BookingTime.Jordan)
        .ToString("dd MMM", CultureInfo.InvariantCulture);
    private static string BookingUrl(MemberBookingItem item) => "/Users/Bookings/Details?id=" + item.Id + "&kind=" + item.Kind;
    private static string BookingStatus(MemberBookingItem item) => item.CompanyBooking && item.Status == "approved" && !item.Expired
        ? "Company invoice" : item.StatusLabel;
    private static MotionLink Dashboard(string area) => Link("Dashboard", "/" + area + "/Dashboard", "grid");
    private static MotionFeature EmptyFeature(string title, string detail, MotionLink link, string photo) =>
        new(title, "", "", detail, "", "", link, photo);

    public static MotionDashboard Member(MemberDashboardPage model)
    {
        var explore = Link("Find a workspace", "/Spaces/Spaces", "search", "Discover desks & meeting rooms");
        var experts = Link("Consult an expert", "/Home/Experts", "briefcase", "Book a session");
        var planner = Link("Plan my day", "/Users/Planner", "calendar", "Organize your bookings");
        var bookings = Link("My bookings", "/Users/Bookings", "calendar");
        var payments = Link("Review bookings awaiting payment", "/Users/Bookings?status=approved&tab=" + model.PaymentTab, "wallet");
        var wallet = Link("View wallet", "/Users/Wallet", "wallet");
        var inbox = Link("Open your inbox", "/Users/Messages", "chat");
        var next = model.Next.FirstOrDefault();
        var feature = next is null ? EmptyFeature("Next booking", "No upcoming bookings", explore, WorkspacePhoto) :
            new MotionFeature("Next booking", next.Kind == "spaces" ? "Workspace" : "Expert session", next.Name,
                Time(next.StartTime), Date(next.Date), BookingStatus(next),
                next.CanPay ? Link("Review payment", BookingUrl(next) + "&intent=pay", "wallet") : Link("View booking", BookingUrl(next), "arrow-r"),
                next.Kind == "spaces" ? WorkspacePhoto : ExpertPhoto);
        var transactions = model.Activity.Select(t => new MotionRow(
            t.Type switch { "topup" => "Wallet top-up", "refund" => "Refund", "booking" => "Workspace booking", "consultation" => "Expert session", "adjustment" => "Wallet adjustment", _ => t.Type },
            LocalDate(t.CreatedAt), (t.Amount > 0 ? "+" : "") + Money(t.Amount), t.Type == "topup" ? "plus" : "wallet", wallet.Url,
            t.Amount > 0 ? "positive" : "")).ToArray();
        var agenda = model.Next.Select(item => new MotionRow(item.Name, Date(item.Date) + " · " + Time(item.StartTime),
            BookingStatus(item), Count(item.Date.Day), BookingUrl(item), item.Status == "confirmed" ? "confirmed" : "")).ToArray();
        var name = model.Profile?.Name;
        return new("user", "Member overview", string.IsNullOrWhiteSpace(name) ? "Your dashboard" : name,
            "Your bookings, workspace activity and account, at a glance.", explore,
            [Dashboard("Users"), Link("Spaces", explore.Url, "building"), Link("Experts", experts.Url, "briefcase"), planner, bookings],
            [Metric("Wallet balance", model.Balance, wallet, "JOD"), Metric("Upcoming bookings", model.Upcoming, bookings),
             Metric("Unread messages", model.UnreadMessages, inbox), Metric("Monthly bookings", null, Link("View reports", "/Users/Reports", "chart"))],
            "Booking activity", "Workspace bookings and expert consultations over time", ["Workspaces", "Expert sessions"], [],
            "Monthly mix", "Your booking types", "Bookings", [], feature,
            "Account & upcoming schedule", "Latest wallet activity and upcoming reservations", transactions, agenda, bookings,
            [explore, experts, planner], "/Users/Dashboard/MonthlyActivity", Extra:
            [new("Reviews you have written", "", Count(model.Reviews), "star", "/Users/Feedback"),
             .. (model.AwaitingPayment > 0 ? new MotionRow[] {new(payments.Label, "", Count(model.AwaitingPayment), payments.Icon, payments.Url)} : [])]);
    }

    public static MotionDashboard Owner(OwnerDashboardPage model)
    {
        var requests = Link("Review requests", "/Owners/Bookings?status=pending", "inbox", "Manage incoming reservations");
        var spaces = Link("My spaces", "/Owners/Inventory", "building", "Update your workspace inventory");
        var bookings = Link("Bookings", "/Owners/Bookings", "calendar", "See workspace reservations");
        var earnings = Link("Earnings", "/Owners/Financials", "wallet");
        var today = model.Today.FirstOrDefault();
        var feature = today is null ? EmptyFeature("Today's guests", "No paid bookings today", bookings, WorkspacePhoto) :
            new MotionFeature("Today's guests", "Confirmed booking", today.Space, today.Guest + " · " + Time(today.Start),
                Date(today.Date), "Paid", Link("View booking", "/Owners/Bookings/Details/" + today.Id, "arrow-r"), WorkspacePhoto);
        return new("owner", "Owner overview", model.Profile?.Name ?? "Owner dashboard", "Workspace performance, requests and upcoming arrivals.",
            requests, [Dashboard("Owners"), spaces, bookings, earnings, Link("Reports", "/Owners/Reports", "chart")],
            [Metric("Available balance", model.Available, earnings, "JOD"), Metric("Booking requests", model.PendingRequests, requests),
             Metric("Today's bookings", model.TodayCount, bookings), Metric("Active spaces", model.ActiveSpaces, spaces)],
            "Net earnings", "Completed paid bookings · JOD", ["Net earnings"], model.Earnings.Select(x => new MotionPoint(x.label, x.value)).ToArray(),
            "Occupancy right now", "Bookable desks and rooms", "Units",
            [new("Occupied", model.OccupiedUnits), new("Available", Math.Max(0, model.BookableUnits - model.OccupiedUnits))],
            feature, "Requests & today's guests", "Review bookings and see confirmed arrivals",
            model.Requests.Take(3).Select(x => new MotionRow(x.Guest, x.Space + " · " + Date(x.Date), Money(x.Total), "inbox", requests.Url)).ToArray(),
            model.Today.Select(x => new MotionRow(x.Guest, x.Space + " · " + Time(x.Start), "Paid", Count(x.Date.Day), "/Owners/Bookings/Details/" + x.Id, "confirmed")).ToArray(),
            bookings, [requests, spaces, Link("Desk service requests", "/Owners/Bookings?tab=services", "zap", "Track open service requests")], Extra:
            [new("Completed this month", "", Money(model.EarnedThisMonth), "wallet", earnings.Url), new("Upcoming net income", "", Money(model.Upcoming), "chart", earnings.Url)]);
    }

    public static MotionDashboard Expert(ExpertDashboardPage model)
    {
        var requests = Link("Review requests", "/Experts/Meetings?tab=requests", "inbox", "Respond to session requests");
        var calendar = Link("Calendar", "/Experts/Calendar", "calendar", "Manage your availability");
        var wallet = Link("Open wallet", "/Experts/Wallet", "wallet");
        var meetings = Link("Sessions", "/Experts/Meetings", "briefcase", "See all consultations");
        var next = model.Upcoming.FirstOrDefault();
        var feature = next is null ? EmptyFeature("Next session", "No confirmed sessions", calendar, ExpertPhoto) :
            new MotionFeature("Next session", "Confirmed consultation", next.Name, next.Topic + " · " + Time(next.Time),
                Date(next.Date), "Confirmed", meetings, ExpertPhoto);
        var formats = model.Formats.Select(x => new MotionSlice(x.label, x.value)).ToArray();
        return new("expert", "Expert overview", model.Profile?.Name ?? "Expert dashboard", "Your sessions, availability and earnings.",
            calendar, [Dashboard("Experts"), meetings, calendar, wallet, Link("Reports", "/Experts/Reports", "chart")],
            [Metric("Available balance", model.Available, wallet, "JOD"), Metric("New requests", model.RequestsCount, requests),
             Metric("Upcoming sessions", model.UpcomingCount, meetings), Metric("Earnings this month", model.EarnedThisMonth, wallet, "JOD")],
            "Net earnings", "Completed consultations · JOD", ["Net earnings"], model.Earnings.Select(x => new MotionPoint(x.label,x.value)).ToArray(),
            "Session formats", "Confirmed sessions by format", "Sessions", formats, feature,
            "Requests & upcoming sessions", "Review incoming requests and confirmed sessions",
            model.Requests.Take(3).Select(x => new MotionRow(x.Name, x.Topic + " · " + Date(x.Date), "Pending", "inbox", requests.Url)).ToArray(),
            model.Upcoming.Select(x => new MotionRow(x.Name, Date(x.Date) + " · " + Time(x.Time), "Confirmed", Count(x.Date.Day), meetings.Url, "confirmed")).ToArray(),
            meetings, [requests, calendar, meetings], Extra:
            [new("Upcoming net income", "", Money(model.UpcomingEarnings), "chart", wallet.Url)], Rating:new(model.Rating, model.ReviewsCount));
    }

    public static MotionDashboard Company(CompanyDashboardPage model)
    {
        var book = Link("Book for the team", "/Companies/Booking", "plus", "Find a workspace or an expert");
        var bookings = Link("Team bookings", "/Companies/Bookings", "calendar", "View upcoming reservations");
        var invoices = Link("Review invoices", "/Companies/Organisation/Invoices", "wallet", "Review outstanding billing");
        var reports = Link("Reports", "/Companies/Reports", "chart");
        var next = model.Upcoming.FirstOrDefault();
        var feature = next is null ? EmptyFeature("Next team booking", "No confirmed team reservations", book, TeamPhoto) :
            new MotionFeature("Next team booking", "Confirmed reservation", next.Title, Time(next.Time),
                Date(next.Date), CompanyDashboardPage.StatusLabel(next.Status), bookings, TeamPhoto);
        var slices = model.Budget > 0
            ? new MotionSlice[] { new("Committed", model.Spend), new("Remaining", model.Remaining) }
            : [new("Overdue", model.OverdueInvoices), new("Other open invoices", Math.Max(0, model.OpenInvoices - model.OverdueInvoices))];
        return new("company", "Company overview", model.CompanyName, "Team bookings, commitments and billing at a glance.",
            book, [Dashboard("Companies"), book, bookings, invoices, reports],
            [Metric("Committed this month", model.Spend, reports, "JOD"), Metric("Budget remaining", model.Budget > 0 ? model.Remaining : null, reports, "JOD"),
             Metric("Upcoming for your team", model.UpcomingCount, bookings), Metric("Outstanding invoices", model.Outstanding, invoices, "JOD")],
            "Monthly commitments", "Paid and invoiced services · JOD", ["Commitments"], model.Months.Select(x => new MotionPoint(x.Label,x.Amount)).ToArray(),
            model.Budget > 0 ? "Monthly budget" : "Open invoices", model.Budget > 0 ? "Committed and remaining" : "Billing by urgency",
            model.Budget > 0 ? "JOD" : "Invoices", slices, feature, "Billing & upcoming schedule", "Open invoices and confirmed team bookings",
            model.Invoices.Select(x => new MotionRow(x.Number, CompanyDashboardPage.StatusLabel(x.Status) + (x.DueAt is DateTime due ? " · " + LocalDate(due) : ""), Money(x.Total), "wallet", "/Companies/Organisation/Invoice/" + x.Id)).ToArray(),
            model.Upcoming.Select(x => new MotionRow(x.Title, Date(x.Date) + " · " + Time(x.Time), CompanyDashboardPage.StatusLabel(x.Status), Count(x.Date.Day), "/Companies/Dashboard/Details/" + x.Id + "?kind=" + x.Kind, "confirmed", true)).ToArray(),
            bookings, [book, invoices, Link("Manage your team", "/Companies/Organisation/Team", "users", "View your team members")], TeamSize:model.TeamCount, Extra:
            [new("Awaiting provider approval", "", Count(model.AwaitingApproval), "clock", bookings.Url),
             new("Awaiting payment", "", Count(model.AwaitingPayment), "wallet", bookings.Url),
             new("Reviews to give", "", Count(model.ReviewsDue), "star", bookings.Url),
             .. model.OverBudget > 0 ? new MotionRow[] { new("Over budget by", "", Money(model.OverBudget), "chart", reports.Url) } : [],
             .. model.OtherCurrencyInvoices > 0 ? new MotionRow[] { new("Invoices in other currencies", "Excluded from JOD totals", Count(model.OtherCurrencyInvoices), "wallet", invoices.Url) } : []]);
    }

    public static MotionDashboard Admin(AdminDashboardPage model)
    {
        var overview = model.Overview!;
        var approvals = Link("Review approvals", "/Admin/Approvals", "inbox", "Workspaces, experts and companies");
        var finance = Link("Financial report", "/Admin/Financials/Report", "wallet", "Review platform payments");
        var support = Link("Support tickets", "/Admin/Support?status=open", "chat", "Review open support requests");
        var payouts = Link("Payout requests", "/Admin/Financials?tab=payouts&state=pending", "wallet", "Review provider payouts");
        var queues = new[] { (Action: approvals, Count: overview.PendingApprovals), (Action: payouts, Count: overview.PendingPayouts), (Action: support, Count: overview.OpenSupport) };
        var first = queues.FirstOrDefault(x => x.Count > 0);
        var feature = first.Action is null ? EmptyFeature("Review queue", "No open items in these queues", approvals, "") :
            new MotionFeature("Review queue", "Needs attention", first.Action.Label, first.Action.Description,
                "", Count(first.Count), first.Action, "");
        var states = overview.BookingsByStatus.Keys.Union(overview.ConsultationsByStatus.Keys).OrderBy(x=>x).ToArray();
        return new("admin", "Administration overview", "Platform overview", "Bookings, financial activity and review queues.",
            approvals, [Dashboard("Admin"), approvals, finance, support],
            [Metric("Approval requests", overview.PendingApprovals, approvals), Metric("Payout requests", overview.PendingPayouts, payouts),
             Metric("Open support tickets", overview.OpenSupport, support), Metric("Platform revenue", overview.Revenue, finance, "JOD")],
            "Booking activity", "Total reservations by recorded status", ["Workspaces", "Expert sessions"],
            states.Select(x=>new MotionPoint(x.Replace('_',' '), overview.BookingsByStatus.GetValueOrDefault(x), overview.ConsultationsByStatus.GetValueOrDefault(x))).ToArray(),
            "Platform community", "Stored account and workspace totals", "Records",
            [new("Members", overview.Members), new("Space owners", overview.Owners), new("Experts", overview.Experts), new("Companies", overview.Companies), new("Workspaces", overview.Spaces)],
            feature, "Recent administration activity", "Latest actions recorded on the platform",
            queues.Select(x=>new MotionRow(x.Action.Label,x.Action.Description,Count(x.Count),x.Action.Icon,x.Action.Url)).ToArray(),
            overview.Audit.Select(x=>new MotionRow(x.Action,LocalDate(x.CreatedAt),"","clock")).ToArray(),
            Link("Review approvals", "/Admin/Approvals", "inbox"), [finance, Link("Manage users", "/Admin/Management", "users"), support], Discrete:true, Extra:
            [new("Paid volume", "", Money(overview.Gmv), "wallet", finance.Url),
             new("Workspace bookings", "", Count(overview.Bookings), "building", finance.Url),
             new("Expert sessions", "", Count(overview.Consultations), "briefcase", finance.Url),
             new("Snapshot updated", "", LocalDate(model.LoadedAt), "clock")]);
    }
}


