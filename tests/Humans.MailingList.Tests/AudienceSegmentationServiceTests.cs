using AwesomeAssertions;
using Humans.MailingList.Services;
using Humans.Settings.Contracts;
using Humans.Tickets.Contracts;
using Humans.Users.Contracts;
using NodaTime;
using NSubstitute;

namespace Humans.MailingList.Tests;

public class AudienceSegmentationServiceTests
{
    [HumansFact]
    public async Task AudienceEvents_IncludeMatchedAttendeesWithoutMatchedBuyers()
    {
        var older = Event(2025);
        var newer = Event(2026);
        var unmatched = Event(2024);
        var attendeeId = Guid.NewGuid();
        var buyerId = Guid.NewGuid();
        var users = Substitute.For<IUserService>();
        users.GetAllUserInfosAsync(Arg.Any<CancellationToken>()).Returns(new List<UserInfo>
        {
            UserInfoFixtures.FromUser(new User { Id = attendeeId, State = UserState.Active }, profile: EmptyProfile()),
            UserInfoFixtures.FromUser(new User { Id = buyerId }),
            UserInfoFixtures.FromUser(new User { Id = Guid.NewGuid() }),
        });
        var tickets = Substitute.For<ITicketService>();
        tickets.GetTicketOrdersAsync(Arg.Any<CancellationToken>()).Returns(new List<TicketOrderInfo>
        {
            new(Guid.NewGuid(), null, 100m,
                TicketPaymentStatus.Paid, older.Id, Instant.FromUtc(2026, 1, 1, 0, 0), null, false,
                [new(Guid.NewGuid(), null, null, null, TicketAttendeeStatus.Valid, attendeeId)]),
            new(Guid.NewGuid(), null, 100m,
                TicketPaymentStatus.Paid, newer.Id, Instant.FromUtc(2026, 1, 1, 0, 0), buyerId, true, []),
            new(Guid.NewGuid(), null, 100m,
                TicketPaymentStatus.Paid, unmatched.Id, Instant.FromUtc(2024, 1, 1, 0, 0), null, false, []),
        });
        var settings = Substitute.For<ISettingsService>();
        settings.GetAllEventSettingsAsync(Arg.Any<CancellationToken>()).Returns([older, newer, unmatched]);
        var service = new AudienceSegmentationService(users, tickets, settings);

        var allTime = await service.GetAudienceSegmentationAsync(null);
        allTime.Events.Should().BeEquivalentTo([older, newer]);
        allTime.WithTicket.Should().Be(2);
        allTime.WithBoth.Should().Be(1);
        allTime.WithNeither.Should().Be(1);

        var selected = await service.GetAudienceSegmentationAsync(older.Id);
        selected.Events.Should().BeEquivalentTo(allTime.Events);
        selected.SelectedEvent.Should().Be(older);
        selected.WithTicket.Should().Be(1);
        selected.WithBoth.Should().Be(1);
        selected.WithNeither.Should().Be(2);
    }

    [HumansFact]
    public async Task WithProfile_NamesNotFilled_IsNotCounted()
    {
        var users = Substitute.For<IUserService>();
        users.GetAllUserInfosAsync(Arg.Any<CancellationToken>()).Returns(new List<UserInfo>
        {
            UserInfoFixtures.FromUser(new User { Id = Guid.NewGuid(), State = UserState.Active }, profile: EmptyProfile()),
            UserInfoFixtures.FromUser(new User { Id = Guid.NewGuid(), State = UserState.Bare }, profile: EmptyProfile()),
        });
        var tickets = Substitute.For<ITicketService>();
        tickets.GetTicketOrdersAsync(Arg.Any<CancellationToken>()).Returns(new List<TicketOrderInfo>());
        var settings = Substitute.For<ISettingsService>();
        settings.GetAllEventSettingsAsync(Arg.Any<CancellationToken>()).Returns([]);

        var result = await new AudienceSegmentationService(users, tickets, settings).GetAudienceSegmentationAsync(null);

        result.WithProfile.Should().Be(1);
        result.WithNeither.Should().Be(1);
    }

    private static EventSettingsInfo Event(int year) => new(
        Guid.NewGuid(), $"Burn {year}", year, "Europe/Madrid", new LocalDate(year, 7, 7), -7, 6, 9,
        new Dictionary<int, int>(), null, null);

    private static ProfileInfo EmptyProfile() => new(
        City: null, CountryCode: null, Latitude: null, Longitude: null, PlaceId: null,
        Bio: null, Pronouns: null, BirthdayDay: null, BirthdayMonth: null, EmergencyContactName: null,
        EmergencyContactPhone: null, EmergencyContactRelationship: null, HasCustomPicture: false,
        ProfilePictureContentType: null, ProfilePictureFileKey: null, CreatedAt: default, UpdatedAt: default,
        ContributionInterests: null, BoardNotes: null, NoPriorBurnExperience: false,
        ContactFields: [], Languages: [], VolunteerHistory: []);
}
