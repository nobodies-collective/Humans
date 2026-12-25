namespace Humans.Base.Models;

/// <summary>
/// The one help block Base still owns: the cross-section FAQ. Per-section Guide and
/// Glossary markdown is contributed by the owning section through
/// <see cref="Humans.Base.Interfaces.ISectionHelp"/> and lives in that section's
/// <c>Docs/help/</c> folder. Content is updated via code releases — no admin editing.
/// </summary>
public static class SectionHelpContent
{
    /// <summary>
    /// Curated answers, distinct from the community FAQ. Check event-specific answers
    /// against the sale in question and general advice against the owning section.
    /// </summary>
    public const string Faq = """
        ## Tickets

        **Q: Can I transfer my ticket to my partner / someone else?**
        Not by handing the ticket over. For a ticket bought in Humans, once resale is open, offer it
        for resale at /Tickets/Buy/Mine and invite the person by email: they get a link to buy it in
        their own name. Otherwise email tickets@nobodies.team.

        **Q: I bought a ticket under a different email address.**
        Check the event and where you bought it. For imported tickets, verify the attendee email at
        /Profile/Me/Emails and contact the ticket team if the order is missing. For a Humans purchase, check the named
        holder at /Tickets/Buy/Mine. Buying for someone else does not give you their ticket.

        **Q: My ticket sold in resale. When will I get my money?**
        The evening run can request a refund to the original payment method once at least 12 hours
        have passed and payment checks succeed. A payment issue can delay it or require team review.

        **Q: How do I download my ticket? Is there a PDF?**
        There is no PDF. Your ticket with its QR code is in the email sent when it was paid for, and
        always at /Tickets/Buy/Mine. Show the code at the gate and bring photo ID.

        **Q: I paid, but I have no ticket.**
        Look at /Tickets/Buy/Mine first; the code there works without the email. Some payment methods
        settle later, and the ticket is issued then. If it stays missing, email tickets@nobodies.team.

        **Q: I can't come. Can I get a refund?**
        There is no refund request. If the event has resale, offer your ticket at /Tickets/Buy/Mine:
        once it sells, what was paid goes back to the original payment method. If it does not sell
        there is no refund, and the ticket still lets you in. Donations are not refunded. For a rare
        case such as a death or serious illness just before the event, email tickets@nobodies.team.

        **Q: The name on my ticket is wrong.**
        You cannot rename a ticket. Email tickets@nobodies.team; they can correct your legal name on it.

        **Q: What does a ticket cost?**
        /Tickets/Buy shows your own price. It depends on the event, the date and what you qualify for.

        **Q: I'm working shifts — when do I get my early-entry ticket?**
        Early entry is automatic for people working shifts — generally from the day before your first
        shift. For specifics, contact the volunteer coordinators.

        **Q: How many shifts do I need to work to get a ticket?**
        Humans gives no ticket for working shifts. What they get you is early-entry access and
        cantina food. You still need your own event ticket, from /Tickets/Buy.

        **Q: How do I get a low-income / discount ticket?**
        Humans has no form to apply for a low-income ticket; ask tickets@nobodies.team whether and how
        you can apply for an event. If you get it, you are told by email, it shows on your profile
        under your grants, and /Tickets/Buy charges you the lower price. The same page offers an age
        check for the under-26 price while an event has one, and shows any other price you qualify for.

        **Q: Can I request an acompañante / companion ticket?**
        If the event offers this option, open your valid adult ticket at /Tickets/Buy/Mine. Enter your
        companion’s verified Humans email and a short explanation. The ticketing team reviews it.
        For other accessibility needs, email tickets@nobodies.team.

        ## Shifts

        **Q: Where do I see my shifts?**
        /Shifts/Mine — your personal shift list. The main /Shifts page is for browsing and signing up.

        **Q: How do I sign up for a shift?**
        Browse open shifts at /Shifts, hit Sign Up on the slot (or "Sign up for N dates" for a
        multi-day block). You will get a confirmation showing the phase, dates, and when you are
        expected on site. Most shifts confirm immediately; some need coordinator approval, and you get an
        in-app notice at /Notifications when it is approved or refused. A coordinator can also
        "voluntell" (directly assign) you.

        **Q: How do I cancel / decline / withdraw from a shift? (I signed up by mistake)**
        Open /Shifts/Mine and confirm Bail or Withdraw. A multi-day block goes together.
        Once early entry closes, ask a shift administrator about changing an early-entry shift.

        **Q: Why can't I sign up for a shift, or bail from one?**
        Signing up is refused when the shift is full or over, when it overlaps a shift you are
        confirmed on, or when one day of the dates you picked clashes or is already yours. Once early
        entry has closed you can neither join nor bail from a shift before gate opening; ask the team's
        coordinator. While shift browsing is closed you cannot sign yourself up at all.

        **Q: How many shifts should I do?**
        Humans sets no minimum and no maximum. A team may ask for a minimum number of days: read the
        shift's description or ask its coordinator.

        **Q: My shifts aren't showing up.**
        Check /Shifts/Mine directly. If a confirmed shift is genuinely missing there, report it via
        /Issues.

        **Q: Which shifts need help / are understaffed?**
        Browse /Shifts and look for slots with open spots — you can filter by department, dates, and
        phase.

        ## Teams, roles and camps

        **Q: What does a team do, and how do I join it?**
        Open it from /Teams. Its page says what it does and who coordinates it, and you join there;
        some teams approve each request. /Roles shows which roles a team has, which are open and who
        to talk to.

        **Q: How do I become consent lead, LNT lead or another lead of my camp?**
        Ask your camp lead: they give out the camp's roles on the camp's members page, for one event at
        a time. A role on a team is given by that team's coordinator.

        ## Profile

        **Q: What's missing to complete my profile?**
        Complete your profile’s burner name and legal first and last names to open the main app.
        Check /Consent for required signatures. Eligible humans join the Volunteers team on sync.
        The profile completion bar tracks optional details like your picture, bio and birthday.

        **Q: How do I change my email / add a new one?**
        Go to /Profile/Me/Emails, add the new address (you will get a verification link sent to it),
        then set it as your primary. Your sign-in is tied to your Google login / magic-link, which is
        separate from the addresses listed here.

        **Q: How do I read messages sent to me / where is my inbox?**
        Profile messages go to your email. Check /Profile/Me/Emails for the address. You can
        reply by email only when the sender includes contact info. In-app notifications are
        separate and appear at /Notifications, with tabs for Unread, My work (actions waiting for you)
        and History.

        **Q: Why does the "Send <name> a message" button appear on some profiles but not others?**
        It shows only when all three are true: it is not your own profile; the person has no email
        address set to "all active profiles" visibility (if their address is already visible to you,
        you can just email them directly); and they have not switched off facilitated messages in
        their communication preferences. Messages are capped at 2000 characters.

        **Q: How do I find a specific person?**
        Use the magnifying glass in the top navigation or go to /Search. Enter at least two
        characters, or paste the full profile ID. If the person merged accounts, an old ID can still
        find the current profile. You can also open /Profile/<id> directly.

        Search matches burner names and public profile details such as city, bio, pronouns,
        contribution interests and contact details shared with all active profiles. It skips
        languages. People with the Users Admin, Board or Admin role can also search legal names,
        verified email addresses and private contact details.

        If a common name gives too many matches, check /Teams for people you work with or try the
        community channels linked in the footer at https://nobodies.team/.

        ## Account & privacy

        **Q: How do I delete my account / download my data?**
        At /Consent/MyData download your account data (some fields are masked) or request deletion.
        Your roles and team memberships end immediately and cancelling won’t restore them automatically.
        Erasure can start after 21 days. A ticket, even one you get later, can delay it.
        Cancel before the scheduled date on My Data or the pending deletion page.

        ## The event

        **Q: When is the event?**
        See CurrentEvent in the user context for the gate opening and the other dates.

        **Q: Where is it, how do I get there, and what are the gate hours?**
        Humans holds no address, directions or gate hours. Travel information is at
        https://nobodies.team/getting-there.html; it says the exact address and map coordinates are
        shared with ticket holders closer to the event.

        **Q: Where is the programme, and how do I add a workshop or event?**
        While the event guide is switched on, /Events/Browse shows the approved programme and
        /Events/Submit sends in your own event during the submission window. A moderator approves it
        before anyone sees it. For a camp, its Camp Lead or Workshop Lead sends it in.

        ## Travel

        **Q: Where can I offer a lift or ask for a ride?**
        If Rideshare is enabled and you have app access, use /Rideshare to offer a trip or request a seat.

        ## About the assistant / out of scope

        **Q: Are you an AI? What can you do?**
        Yes — I'm an AI helper built into the app. I answer questions about how the Humans system works
        (shifts, teams, camps, profiles, governance, tickets) and can look up your own teams, roles, and
        history. I can't act for you (sign you up, edit your profile) or see other people's data.

        **Q: Forum / external community / other comms channels?**
        That's outside the Humans app. The main site is https://nobodies.team/ — links for the community
        channels (Discord, Telegram, WhatsApp) are in the footer there.
        """;
}
