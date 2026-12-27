<!-- freshness:triggers
  src/Sections/Humans.Development/Services/**
  src/Sections/Humans.Development/Controllers/**
  src/Sections/Humans.Development/Data/**
  src/Sections/Humans.Development/Humans.Development.csproj
-->
<!-- freshness:flag-on-change
  The one list of what Development uses from other sections: review when a seeder, a controller or a project reference changes.
-->

# Development — Data Access

Development has no repository: nothing reads or writes `demo_ledger`. Every write goes through the owning section's service.

## What it uses from other sections

| Section | Surface used |
|---------|--------------|
| Users / Profiles | `IUserSignInService`, `IAccountProvisioningService.CreateAccountAsync`, `IUserService`, `IUserWrite`, `IUserEmailService`, `IProfileEditorService`, `IContactFieldService`, `IHumanLifecycleService` |
| Auth | `ISystemRoleService` for login eligibility; `ISystemRoleWrite` for persona role seeding; `RoleCatalog` for the persona list |
| Teams | `ITeamService`, `ITeamWrite`, `ITeamSeeding`, `ISystemTeamSync` |
| Roles | `IRoleSeeding`: the Coordinator and City Planning personas' coordinator roles |
| Camps | `ICampService`, `ICampSeeding`, `ICampRoleSeeding` |
| Consent | `IConsentSubmission`, `IConsentService` |
| City Planning | `CityPlanningOptions` - the dev city-planning team slug |
| Email | `MessageCategory` for the sample composer |
| Tickets | `TicketAttendeeStatus` for sample table rows |
| Audit | `IAuditLogService`: one entry per account the contact scrub changed |

No section uses Development. The Shell reaches it twice, both by name: `/Account/Login` renders `_DevLoginPanel`, and `DevLoginControllerExclusionProvider` finds `DevLoginController`.
