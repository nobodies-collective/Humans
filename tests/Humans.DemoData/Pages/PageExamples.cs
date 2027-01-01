using AngleSharp.Dom;
using Humans.Agent.Services;
using Humans.Base.Extensions;
using Humans.Budget.Contracts;
using Humans.Calendar.Services;
using Humans.Calendar.Services.Dtos;
using Humans.Camps.Contracts;
using Humans.Consent.Services;
using Humans.DemoData.Agent;
using Humans.DemoData.Barrios;
using Humans.DemoData.Calendar;
using Humans.DemoData.Email;
using Humans.DemoData.Events;
using Humans.DemoData.Governance;
using Humans.DemoData.Host;
using Humans.DemoData.People;
using Humans.DemoData.Programme;
using Humans.DemoData.Surveys;
using Humans.DemoData.Roles;
using Humans.DemoData.Teams;
using Humans.DemoData.Telling;
using Humans.DemoData.Tickets;
using Humans.Didit.Contracts;
using Humans.Expenses.Contracts;
using Humans.Finance.Contracts;
using Humans.Google.Contracts;
using Humans.Governance.Services;
using Humans.Governance.Services.Dtos;
using Humans.Holded.Models;
using Humans.Holded.Services;
using Humans.Pleo.Models;
using Humans.Pleo.Services;
using Humans.Roles.Contracts;
using Humans.Shifts.Services;
using Humans.Shifts.Services.Dtos;
using Humans.Stripe.Models;
using Humans.Stripe.Services;
using Humans.Teams.Contracts;
using Humans.Tickets.Services.Delivery;
using Humans.Workgroups.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;
using NodaTime.Text;

namespace Humans.DemoData.Pages;

/// <summary>
/// For every page whose address names a record: which record of the story, who opens it, and words the page must show. A
/// new page like that gets a line here; until then the list of pages names it as a gap.
/// </summary>
internal sealed class PageExamples(DemoApp app, Cast cast)
{
    private const string Volunteer = NamedPeople.Volunteer;
    private const string Founder = NamedPeople.Founder;
    private const string Chair = NamedPeople.Chair;
    private const string Treasurer = NamedPeople.Treasurer;
    private const string MapMaker = NamedPeople.MapMaker;
    private const string ConsentAdmin = NamedPeople.ConsentAdmin;
    private const string TeamsAdmin = NamedPeople.TeamsAdmin;
    private const string ShiftsAdmin = NamedPeople.ShiftsAdmin;
    private const string TicketsAdmin = NamedPeople.TicketsAdmin;
    private const string CampsAdmin = NamedPeople.CampsAdmin;
    private const string EventsAdmin = NamedPeople.EventsAdmin;
    private const string GateLead = "gate-lead";
    private const string Anybody = PageCatalog.Anonymous;

    private const string Rota = "rota:this:team:gate:Night gate";
    private const string Guide = "workgroup:welcome-guide";
    private const string OpenSurvey = "survey:workshops";
    private const string DraftSurvey = "survey:next";
    private const string Open = "assembly:next";
    private const string Closed = "assembly:second";
    private const string Draft = "assembly:later";

    private static readonly BarrioPlan Barrio = BarrioPlans.All.Single(b => b.Key is BarrioPlans.Siesta);

    /// <summary>
    /// One record of the story and somebody who opens it. <paramref name="Shows"/> is text, or text by culture where the
    /// page follows the reader's language; null when it has no words of its own. <paramref name="Values"/> has one for each parameter
    /// of the address, in order.
    /// </summary>
    internal sealed record Example(PageKind Kind, string Actor, Audience Audience, object? Shows, object[] Values)
    {
        public string Query { get; init; } = "";
    }

    /// <summary>A page for members or visitors, so it is translated.</summary>
    private static Example Page(string actor, object? shows, params object[] values) => new(PageKind.Page, actor, Audience.Public, shows, values);

    /// <summary>A page for whoever runs something, in English only.</summary>
    private static Example Admin(string actor, object? shows, params object[] values) => new(PageKind.Page, actor, Audience.Restricted, shows, values);

    private static Example File(string actor, params object[] values) => new(PageKind.File, actor, Audience.Public, null, values);

    /// <summary>What a script on a page asks for.</summary>
    private static Example Data(string actor, object shows, params object[] values) => new(PageKind.Data, actor, Audience.Public, shows, values);

    private static Example Redirect(string actor, params object[] values) => new(PageKind.Redirect, actor, Audience.Public, null, values);

    /// <summary>Null for an action nobody wrote an example for.</summary>
    public async Task<Example?> FindAsync(string action) => action switch
    {
        "SystemRoles/AddRole" or "ProfileEmails/AdminEmails" or "UsersAdmin/AdminDetail" or "MemberOutbox/AdminOutbox" or "Google/Human" =>
            Admin(ConsentAdmin, cast[Volunteer].Name, cast[Volunteer].Id),
        "ConsentReviewQueue/Detail" => Admin(ConsentAdmin, cast[NamedPeople.Flagged].Name, cast[NamedPeople.Flagged].Id),
        "ProfileView/ViewProfile" or "ProfileView/Popover" or "FacilitatedMessage/SendMessage" => Page(Volunteer, cast[GateLead].Name, cast[GateLead].Id),
        // Only for the coordinators a public team page names.
        "ProfileView/PublicPopover" => Page(Anybody, cast["site-lead"].Name, cast["site-lead"].Id),

        "Calendar/Team" => Page(Volunteer, "City Planning", cast.Id(TeamPlans.CityPlanning)),
        "Calendar/Event" => Page(Volunteer, CalendarPlans.MapEvening, MapEvening),
        "Calendar/Edit" => Page(MapMaker, CalendarPlans.MapEvening, MapEvening),
        "Calendar/EditOccurrence" => Page(MapMaker, null, MapEvening, await NextMapEveningAsync()),

        "CampAdmin/RolesDrillDown" => Admin(CampsAdmin, CampSystemRoles.CampLeadName, CampSystemRoles.CampLeadSlug),
        "CampAdmin/EditRole" => Admin(CampsAdmin, BarrioPlans.Jobs[0].Name, await BarrioJobAsync(BarrioPlans.Jobs[0].Slug)),
        "Camp/Details" => Page(Anybody, Barrio.Name, await BarrioSlugAsync()),
        "Camp/SeasonDetails" => Page(Anybody, Barrio.Name, await BarrioSlugAsync(), ThisYear),
        "Camp/Contact" => Page(Volunteer, Barrio.Name, await BarrioSlugAsync()),
        "Camp/Edit" or "Container/Index" or "Events/BarrioSubmit" => Page(BarrioLead, Barrio.Name, await BarrioSlugAsync()),
        "Camp/Members" => Page(BarrioLead, cast[BarrioLead].Name, await BarrioSlugAsync()),
        // Sent back, so it can still be changed.
        "Events/BarrioEdit" => Page(BarrioPlans.All.Single(b => b.Key is BarrioPlans.Stars).Lead, "Fem un rellotge de sol",
            await BarrioSlugAsync(BarrioPlans.Stars), cast.Id("act:Fem un rellotge de sol")),
        "Events/BulkUploadTemplate" => File(BarrioLead, await BarrioSlugAsync()),
        "CityPlanning/ContainerMap" => Admin(MapMaker, null, ThisYear),
        "CityPlanning/PrintContainerPlacements" => Admin(MapMaker, "Radios, vests and torches", ThisYear),
        "CityPlanning/Containers" => Admin(MapMaker, "Hamaques", ThisYear),

        "EventsAdmin/EditVenue" => Admin(EventsAdmin, ProgrammePlans.Dome, cast.Id($"venue:{ProgrammePlans.Dome}")),
        "EventsAdmin/EditCategory" => Admin(EventsAdmin, "Food and drink", cast.Id("act-kind:Food and drink")),
        "EventsModeration/Edit" => Admin(EventsAdmin, "Croquetas de mi abuela", cast.Id("act:Croquetas de mi abuela")),
        "Events/Edit" => Page(Volunteer, "Croquetas de mi abuela", cast.Id("act:Croquetas de mi abuela")),

        "Team/Details" => Page(Volunteer, TeamPlans.Of(TeamPlans.Gate).Name, await TeamSlugAsync(TeamPlans.Gate)),
        "Team/Join" => Page(Volunteer, TeamPlans.Of(TeamPlans.Ice).Name, await TeamSlugAsync(TeamPlans.Ice)),
        "Team/Leave" => Page(RoleScenes.FirstHolder("Shift desk"), TeamPlans.Of(TeamPlans.SiteOperations).Name, await TeamSlugAsync(TeamPlans.SiteOperations)),
        "Team/EditTeam" => Admin(TeamsAdmin, TeamPlans.Of(TeamPlans.Gate).Name, cast.Id(TeamPlans.Gate)),
        "Team/GetTeamGoogleResources" => Data(TeamsAdmin, "Google Group", cast.Id(TeamPlans.Gate)),
        "TeamAdmin/Members" or "TeamAdmin/EditPage" or "TeamAdmin/EarlyEntry" =>
            Admin(GateLead, TeamPlans.Of(TeamPlans.Gate).Name, await TeamSlugAsync(TeamPlans.Gate)),
        "TeamAdmin/Roster" => Admin(Chair, cast[GateLead].Name, await TeamSlugAsync(TeamPlans.Gate)),
        "TeamAdmin/SearchUsers" => Data(GateLead, cast[NamedPeople.LongName].Id, await TeamSlugAsync(TeamPlans.Gate)) with { Query = "?q=Fairy" },
        "TeamAdmin/LookupTicket" => Data(GateLead, cast[Buyer].Id, await TeamSlugAsync(TeamPlans.Gate)) with { Query = "?q=" + await BarcodeAsync() },
        "TeamMessage/SendMessage" => Page(GateLead, cast["gate-second"].Name, cast.Id(TeamPlans.Gate), cast["gate-second"].Id),
        "TeamResources/Index" => Admin(TeamsAdmin, TeamPlans.Of(TeamPlans.Gate).Name, await TeamSlugAsync(TeamPlans.Gate)),
        "Google/Resource" => Admin(Chair, (await GroupAsync()).Name, (await GroupAsync()).Id),
        "Roles/Owner" => Admin(GateLead, TeamPlans.Of(TeamPlans.Gate).Name, TeamOwner.Kind, await TeamSlugAsync(TeamPlans.Gate)),
        "Roles/Role" => Page(Volunteer, "Night captain", TeamOwner.Kind, await TeamSlugAsync(TeamPlans.Gate), await RoleSlugAsync("Night captain")),
        "Roles/StepDown" => Page(RoleScenes.FirstHolder("Shift desk"), "Shift desk", TeamOwner.Kind, await TeamSlugAsync(TeamPlans.SiteOperations), await RoleSlugAsync("Shift desk")),
        "Roles/EditText" => Page(RoleScenes.FirstHolder("Shift desk"), "Shift desk", TeamOwner.Kind, await TeamSlugAsync(TeamPlans.SiteOperations), await RoleSlugAsync("Shift desk"), "RunBook"),
        "Roles/TextHistory" => Page(TeamsAdmin, "Teekanne vom Dienst", TeamOwner.Kind, await TeamSlugAsync(TeamPlans.Welfare), await RoleSlugAsync("Teekanne vom Dienst"), "RunBook"),

        "ShiftAdmin/Index" or "ShiftAdmin/EmailTeamRotas" or "Shifts/SummaryTeam" =>
            Admin(ShiftsAdmin, TeamPlans.Of(TeamPlans.Gate).Name, await TeamSlugAsync(TeamPlans.Gate)),
        "ShiftAdmin/EmailRota" or "Shifts/SummaryRota" => Admin(ShiftsAdmin, "Night gate", await TeamSlugAsync(TeamPlans.Gate), cast.Id(Rota)),
        "Tasks/Team" => Page(Volunteer, TeamPlans.Of(TeamPlans.Gate).Name, await TeamSlugAsync(TeamPlans.Gate)),
        "Tasks/Details" => Page(Volunteer, "Ask for prices for ten radios", cast.Id("task:Ask for prices for ten radios")),

        "AdminLegalDocuments/EditLegalDocument" => await LegalTextAsync(),
        "Guide/Document" => Page(Anybody, "Getting Started", "GettingStarted"),
        "Issues/Detail" => Page(Volunteer, "Mi turno sale dos veces en el calendario del móvil", cast.Id("issue:Mi turno sale dos veces en el calendario del móvil")),
        "Issues/Screenshot" => File(NamedPeople.LongName, cast.Id("issue:Mein Name passt nicht in die Liste")),
        "Agent/Conversation" or "Agent/ConversationDetail" => Page(Volunteer, Talk.Turns[0].Question, await TalkAsync()),
        "AdminAgent/ConversationPrompt" => Admin(Chair, Talk.Turns[^1].Question, await TalkAsync()),

        "GovernanceApplications/Details" => Page(Applicant.Who, Applicant.Why, await ApplicationAsync()),
        "GovernanceApplications/AdminDetail" or "GovernanceBoardVoting/BoardVotingDetail" => Admin(Chair, Applicant.Why, await ApplicationAsync()),
        "Governance/Body" => Page(Volunteer, cast[Chair].Name, "Board"),
        "Governance/Assembly" => Page(Chair, Item(AssemblyPlans.Next, 3), cast.Id(Open)),
        "Governance/Results" => Page(Chair, Item(AssemblyPlans.Second, 2), cast.Id(Closed)),
        "GovernanceAssemblyAdmin/Edit" => Admin(Founder, AssemblyPlans.Later.Place, cast.Id(Draft)),
        "GovernanceAssemblyAdmin/AnnouncePreview" or "GovernanceAssemblyAdmin/VotingOpenedPreview" =>
            Data(Founder, Item(AssemblyPlans.Next, 3), cast.Id(Open)),
        "GovernanceVotesAdmin/Edit" => Admin(Founder, "Uso del nombre de la asociación", cast.Id(Draft + ":2")),
        "GovernanceVotesAdmin/Peek" => Admin(Founder, null, cast.Id(Open + ":3")),
        "GovernanceVotes/Start" => Redirect(Chair, cast.Id(Open)),
        "GovernanceVotes/Item" => Page(Chair, Item(AssemblyPlans.Next, 3), cast.Id(Open), cast.Id(Open + ":3")),
        "GovernanceVotes/Summary" => Page(Chair, Item(AssemblyPlans.Next, 3), cast.Id(Open)),
        "GovernanceVotes/Details" => Page(Volunteer, Item(AssemblyPlans.Next, 3), cast.Id(Open + ":3")),
        "GovernanceVotes/Results" => Redirect(Volunteer, cast.Id(Closed + ":2")),
        "GovernanceVotes/ResultsCsv" => File(Volunteer, cast.Id(Closed + ":2")),

        "Campaign/Edit" or "Campaign/SendWave" => Admin(Founder, "Breakfast in the crew kitchen", cast.Id("campaign:breakfast")),
        "Campaign/Detail" => Admin(TicketsAdmin, "Presale for everybody who worked last year", cast.Id("campaign:presale")),
        "GrantsAdmin/Program" or "GrantsAdmin/Edit" => Admin(Founder, "Build crew", cast.Id("entitlement:Build crew")),
        "PreapprovalsAdmin/Program" or "PreapprovalsAdmin/Edit" => Admin(Treasurer, "Travel support", cast.Id("pot:Travel support")),
        "Preapprovals/Program" => Page(Volunteer, "Travel support", cast.Id("pot:Travel support")),
        "MailerLiteAdmin/Debug" => Admin(Founder, "has-ticket", "has-ticket"),
        "Cron/Job" => Admin(Chair, "tickets-forecast", "tickets-forecast"),
        "Newsletter/Confirm" => Page(Anybody, null, cast.Link(EmailScenes.UnopenedMail)),
        // The links that old campaign mails carry. Newer ones go to the preferences page.
        "Unsubscribe/Index" => Page(Anybody, cast[Volunteer].Name, await AskAsync<IDataProtectionProvider, string>(keys => Task.FromResult(
            keys.CreateProtector("CampaignUnsubscribe").ToTimeLimitedDataProtector().Protect(cast[Volunteer].Id.ToString())))),
        "DiditFake/Index" => Admin(Volunteer, "Fake ID check", (await AskAsync<IDiditService, DiditSession>(didit => didit.StartAsync(new DiditSessionRequest(
            cast[Volunteer].Id, PeopleScenes.Of(Volunteer).First, PeopleScenes.Of(Volunteer).Last, new Uri("http://localhost/Grants"), "en")))).SessionId),

        "StoreAdmin/Edit" => Admin(NamedPeople.StoreAdmin, "Container, 20 ft", cast.Id($"product:{EventScenes.ThisYear}:container")),
        "Store/Order" => Page(BarrioLead, Barrio.Name, cast.Id($"store-order:{EventScenes.LastYear}:{Barrio.Key}")),
        "Store/InvoicePdf" => File(BarrioLead, cast.Id($"store-order:{EventScenes.LastYear}:{Barrio.Key}")),
        "BudgetAdmin/YearDetail" => Admin(Treasurer, (await BudgetAsync()).Name, (await BudgetAsync()).Id),
        "BudgetAdmin/CategoryDetail" or "Budget/CategoryDetail" => await BudgetLineAsync(),

        "Pleo/Entry" => Admin(Treasurer, (await CardPaymentAsync()).Row.Merchant, (await CardPaymentAsync()).Row.Id),
        "Pleo/Receipt" => File(Treasurer, (await CardPaymentAsync()).Row.Id, (await CardPaymentAsync()).Receipts[0].Id),
        "Stripe/Transaction" => Admin(Treasurer, (await StripePaymentAsync()).Id, (await StripePaymentAsync()).Id),
        "Holded/Account" => Admin(Treasurer, (await BookingsAsync()).Account.Name, (await BookingsAsync()).Account.Number),
        "Holded/Entry" => Admin(Treasurer, (await BookingsAsync()).Lines[0].Description, (await BookingsAsync()).Lines[0].EntryNumber),
        "Finance/CreditorStatement" => await CreditorAsync(),

        "Expenses/Detail" or "Expenses/Edit" => Page(Volunteer, "Blue paint", DraftReport),
        "Expenses/NewLine" or "Expenses/Iban" => Page(Volunteer, null, DraftReport),
        "Expenses/LineEdit" => Page(Volunteer, "Blue paint", DraftReport, (await LineAsync(LostPropertyDraft)).Id),
        "Expenses/LineProofs" => Page("infrastructure-second", (await InvoiceAsync()).Description, cast.Id("expense:Shade cloth"), (await InvoiceAsync()).Id),
        "Expenses/Attachment" or "Expenses/AttachmentView" => File(Volunteer, (await LineAsync(LostProperty)).AttachmentId!),

        "TicketsSalesAdmin/Order" => Admin(TicketsAdmin, cast[Buyer].Email, cast.Id(FamilyOrder)),
        "TicketsSupportAdmin/Ticket" => Admin(TicketsAdmin, cast[Buyer].Email, cast.Id(FamilyOrder), await TicketAsync()),
        "TicketBuy/Order" => Page(Buyer, "Nilo Arroyo", cast.Id(FamilyOrder)),
        "TicketBuy/Resale" => Page(TicketPlans.Friends[8], "Elsewhere", cast.Link("mail:seller-waiting-for-a-friend")),
        "TicketCode/Code" => File(Anybody, await AskAsync<TicketCodeImages, string>(async codes => Uri.UnescapeDataString(codes.ImageUrl(await BarcodeAsync()).Segments[^1]))),
        "TicketsPlatformAdmin/Index" => Admin(TicketsAdmin, PretendTicketShop.ShopKey, PretendTicketShop.ShopKey),
        "TicketsSalesAdmin/Orders" => Admin(TicketsAdmin, cast[Buyer].Name, cast.Id(TicketScenes.ThisYear)),
        "TicketsSalesAdmin/Forecast" or "TicketsSupportAdmin/Refunds" or "TicketsSupportAdmin/Resale" or "TicketsSupportAdmin/Cancel"
            or "TicketsSupportAdmin/Companions" or "TicketsSupportAdmin/Report" => Admin(TicketsAdmin, "Elsewhere", cast.Id(TicketScenes.ThisYear)),
        "TicketForecast/Index" => Page(Anybody, "Elsewhere", await ForecastAsync()),

        "Workgroups/Details" => Page(Volunteer, "Welcome guide", await GroupSlugAsync()),
        "Workgroups/Edit" => Admin(Chair, "Welcome guide", await GroupSlugAsync()),
        "Workgroups/CreateMeeting" or "Workgroups/AddLogEntry" or "Workgroups/CreateDocument" => Page(GroupLead, await GroupSlugAsync(), await GroupSlugAsync()),
        "Workgroups/EditMeeting" => Page(GroupLead, "Visit to the print shop", await GroupSlugAsync(), cast.Id($"{Guide}:meeting:Visit to the print shop")),
        "Workgroups/EditLogEntry" => Page(GroupLead, "Two chapters done", await GroupSlugAsync(), (await GroupInfoAsync()).LogEntries
            .Single(e => string.Equals(e.Title, "Two chapters done", StringComparison.Ordinal)).Id),
        "Workgroups/Document" => Page(GroupLead, "Chapter 1: before you arrive", await GroupSlugAsync(), cast.Id($"{Guide}:paper:Chapter 1: before you arrive")),
        "Workgroups/EditDocument" => Page(GroupLead, "Chapter 3: what to pack", await GroupSlugAsync(), cast.Id($"{Guide}:paper:Chapter 3: what to pack")),

        "Survey/Public" => Page(Anybody, Said("workshops", s => s.Title), "workshops"),
        "Survey/PublicPage" => Page(Anybody, Said("workshops", s => s.Questions[0].Prompt), "workshops"),
        "Survey/PublicThankYou" => Page(Anybody, Said("workshops", s => s.Thanks), "workshops"),
        "SurveyAdmin/PreviewEmail" => Page("consent-lead", Said("next", s => s.Title), cast.Id(DraftSurvey)),
        "SurveyAdmin/CheckResult" => Page("consent-lead", "What is still not right?", cast.Id(DraftSurvey)),
        // In the language the survey was written in.
        "SurveyAdmin/Check" or "SurveyAdmin/Edit" or "SurveyAdmin/Translate" => Page("consent-lead", Survey("next").Title["en"], cast.Id(DraftSurvey)),
        "SurveyAdmin/Preview" => Page("consent-lead", Survey("next").Intro["en"], cast.Id(DraftSurvey)),
        "SurveyAdmin/PreviewPage" => Page("consent-lead", Survey("next").Questions[0].Prompt["en"], cast.Id(DraftSurvey)),
        "SurveyAdmin/PreviewThankYou" => Page("consent-lead", Survey("next").Thanks["en"], cast.Id(DraftSurvey)),
        "SurveyAdmin/Send" => Admin("consent-lead", Survey("workshops").Title["es"], cast.Id(OpenSurvey)),
        "SurveyAdmin/Results" => Page("consent-lead", Survey("workshops").Title["es"], cast.Id(OpenSurvey)),
        "SurveyAdmin/ExportCsv" or "SurveyAdmin/ExportJson" => File("consent-lead", cast.Id(OpenSurvey)),
        "SurveyAdmin/Official" => Redirect("consent-lead", cast.Id(OpenSurvey)),

        "ShiftAdmin/SearchVolunteers" => Data(ShiftsAdmin, cast[Volunteer].Id, await TeamSlugAsync(TeamPlans.Gate)) with { Query = $"?query=Firefly&shiftId={await ShiftAsync()}" },
        "ShiftAdmin/SearchTags" => Data(ShiftsAdmin, "[", await TeamSlugAsync(TeamPlans.Gate)),
        _ => null,
    };

    private const string FamilyOrder = "order:family";
    private const string LostProperty = "expense:Boxes for the lost property";
    private const string LostPropertyDraft = "expense:Paint for the lost property hut";

    private static readonly string Buyer = TicketPlans.Special.Single(p => p.Key is FamilyOrder).Buyer;

    private static readonly Talk Talk = AgentPlans.All.Last(t => t.Who is Volunteer);

    /// <summary>Waits for the board, which has started to vote.</summary>
    private static readonly ApplicationPlan Applicant = ApplicationPlans.All.Single(a => a is { Who: "person-061", Day: > ApplicationPlans.LastMeeting });

    private static string BarrioLead => Barrio.Lead;

    private Guid ThisYear => cast.Id(EventScenes.ThisYear);

    private Guid MapEvening => cast.Things.Single(t => t.Key.StartsWith($"meeting:{CalendarPlans.MapEvening}:", StringComparison.Ordinal)).Value;

    private static SurveyPlan Survey(string key) => SurveyPlans.All.Single(s => string.Equals(s.Key, key, StringComparison.Ordinal));

    private static Dictionary<string, string> Said(string survey, Func<SurveyPlan, Texts> what) => Read(what(Survey(survey)), Survey(survey).Language);

    private static Dictionary<string, string> Item(AssemblyPlan assembly, int number) => Read(assembly.Items[number - 1].Name, AssemblyPlans.Official);

    /// <summary>What a reader of each language gets: <paramref name="original"/> where nobody translated it.</summary>
    private static Dictionary<string, string> Read(IReadOnlyDictionary<string, string> texts, string original) =>
        CultureCatalog.SupportedCultureCodes.ToDictionary(c => c, c => texts.GetValueOrDefault(c, texts[original]), StringComparer.Ordinal);

    /// <summary>Asks one of the app's own services, as somebody who may see everything.</summary>
    private Task<T> AskAsync<TService, T>(Func<TService, Task<T>> ask) where TService : notnull =>
        app.AsAsync(cast[Founder], services => ask(services.GetRequiredService<TService>()));

    private async Task<string> TeamSlugAsync(string team) => (await AskAsync<ITeamService, TeamInfo?>(teams => teams.GetTeamAsync(cast.Id(team))))!.Slug;

    private Task<string> BarrioSlugAsync() => BarrioSlugAsync(Barrio.Key);

    private async Task<string> BarrioSlugAsync(string barrio) => (await AskAsync<ICampService, CampInfo?>(camps => camps.GetCampByIdAsync(cast.Id(barrio))))!.Slug;

    private async Task<Guid> BarrioJobAsync(string slug) => (await AskAsync<ICampRoleService, CampRoleDefinitionInfo?>(jobs => jobs.GetDefinitionBySlugAsync(slug)))!.Id;

    private async Task<string> RoleSlugAsync(string name) => (await AskAsync<IRoleService, IReadOnlyList<RoleInfo>>(roles => roles.GetRolesAsync()))
        .Single(r => string.Equals(r.Name, name, StringComparison.Ordinal)).Slug;

    private async Task<string> NextMapEveningAsync()
    {
        var now = SystemClock.Instance.GetCurrentInstant();
        var planned = await AskAsync<ICalendarQueries, IReadOnlyList<CalendarOccurrence>>(calendar =>
            calendar.GetOccurrencesInWindowAsync(now, now + Duration.FromDays(60), World.Zone));
        return InstantPattern.ExtendedIso.Format(planned.First(o => o.EventId == MapEvening).OriginalOccurrenceStartUtc!.Value);
    }

    private async Task<Guid> ShiftAsync() => (await AskAsync<IShiftManagement, IReadOnlyList<ShiftAdminRota>>(shifts =>
        shifts.GetRotasByDepartmentAsync(cast.Id(TeamPlans.Gate), ThisYear))).Single(r => r.Rota.Id == cast.Id(Rota)).Shifts[0].Shift.Id;

    private async Task<GoogleResourceSnapshot> GroupAsync() => (await AskAsync<ITeamResourceService, IReadOnlyList<GoogleResourceSnapshot>>(
        google => google.GetTeamResourcesAsync(cast.Id(TeamPlans.Gate)))).First(r => r.ResourceType is GoogleResourceType.Group);

    private async Task<Example> LegalTextAsync()
    {
        var text = (await AskAsync<IAdminLegalDocumentService, IReadOnlyList<AdminLegalDocumentListItem>>(legal => legal.GetLegalDocumentsAsync(null)))[0];
        return Admin(Chair, text.Name, text.Id);
    }

    private async Task<Guid> TalkAsync() =>
        (await AskAsync<IAgentService, IReadOnlyList<AgentConversationListSnapshot>>(agent => agent.GetHistoryAsync(cast[Volunteer].Id, 1)))[0].Id;

    private async Task<Guid> ApplicationAsync() =>
        (await AskAsync<IGovernanceManagement, IReadOnlyList<UserApplicationSnapshot>>(governance => governance.GetUserApplicationsAsync(cast[Applicant.Who].Id)))
        .MaxBy(a => a.SubmittedAt)!.Id;

    private async Task<BudgetYearDetail> BudgetAsync() => (await AskAsync<IBudgetService, BudgetYearDetail?>(budget => budget.GetActiveYearAsync()))!;

    private async Task<Example> BudgetLineAsync()
    {
        var team = (await BudgetAsync()).Groups.First(g => g.IsDepartmentGroup).Categories[0];
        return Admin(Treasurer, team.Name, team.Id);
    }

    private async Task<PleoEntryView> CardPaymentAsync()
    {
        var spent = await AskAsync<IPleoAdminService, PleoEntriesPage>(pleo => pleo.GetEntriesPageAsync(new PleoEntriesFilter(null, null, null, NoReceipt: false, Unmapped: false)));
        foreach (var row in spent.Rows.Where(r => r.Merchant is not null))
        {
            if (await AskAsync<IPleoAdminService, PleoEntryView?>(pleo => pleo.GetEntryViewAsync(row.Id)) is { Receipts.Count: > 0 } entry)
                return entry;
        }

        throw new InvalidOperationException("no card payment has a receipt");
    }

    private async Task<StripeTransactionRow> StripePaymentAsync() =>
        (await AskAsync<IStripeMirrorAdminService, StripeTransactionsPage>(stripe => stripe.GetTransactionsPageAsync(new StripeTransactionsFilter(null, "charge", null, null)))).Rows[0];

    private async Task<HoldedAccountStatement> BookingsAsync() =>
        (await AskAsync<IHoldedAdminService, HoldedAccountStatement?>(holded => holded.GetAccountStatementAsync(PretendHolded.Bank.Account)))!;

    private async Task<Example> CreditorAsync()
    {
        var owed = (await AskAsync<IFinanceService, IReadOnlyList<CreditorAccountRow>>(async finance => (await finance.ListCreditorAccountsAsync()).Accounts))[0];
        return Admin(Treasurer, owed.Name, owed.SupplierAccountNum);
    }

    private Guid DraftReport => cast.Id(LostPropertyDraft);

    private async Task<ExpenseLineDto> LineAsync(string report) =>
        (await AskAsync<IExpenseReportService, ExpenseReportDto?>(expenses => expenses.GetAsync(cast.Id(report))))!.Lines[0];

    private async Task<ExpenseLineDto> InvoiceAsync() =>
        (await AskAsync<IExpenseReportService, ExpenseReportDto?>(expenses => expenses.GetAsync(cast.Id("expense:Shade cloth"))))!.Lines
        .First(l => l.LineType is ExpenseLineType.Invoice);

    private async Task<string> TicketAsync() =>
        LastPart(await OnPageAsync(TicketsAdmin, $"/Tickets/Admin/Sales/Order/{cast.Id(FamilyOrder)}", "a[href*='/Ticket/']"), "href");

    private async Task<string> ForecastAsync() =>
        LastPart(await OnPageAsync(TicketsAdmin, $"/Tickets/Admin/Sales/{cast.Id(TicketScenes.ThisYear)}/Forecast", "a[href*='/Tickets/Forecast/']"), "href");

    private async Task<string> BarcodeAsync() =>
        (await OnPageAsync(Buyer, $"/Tickets/Buy/Order/{cast.Id(FamilyOrder)}", "main .list-group-item code")).TextContent.Trim();

    /// <summary>For what no service tells, only the page.</summary>
    private async Task<IElement> OnPageAsync(string role, string url, string selector)
    {
        using var browser = new Browser(app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, BaseAddress = app.ClientOptions.BaseAddress }), cast[role].Name);
        await browser.OpenAsync($"/dev/login/users/{cast[role].Id}?returnUrl=/Legal");
        return (await browser.OpenAsync(url)).QuerySelector(selector) ?? throw new InvalidOperationException($"{url} has no {selector}");
    }

    private static string LastPart(IElement link, string attribute) => link.GetAttribute(attribute)!.Split('/')[^1];

    private async Task<WorkgroupInfo> GroupInfoAsync() => (await AskAsync<IWorkgroupService, WorkgroupInfo?>(groups => groups.GetByIdAsync(cast.Id(Guide))))!;

    private async Task<string> GroupSlugAsync() => (await GroupInfoAsync()).Slug;

    private const string GroupLead = "ohana-lead";
}
