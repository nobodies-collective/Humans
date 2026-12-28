<!-- freshness:triggers
  src/Sections/Humans.Users/Services/ContactFieldService.cs
  src/Sections/Humans.Users/Services/UserEmailService.cs
  src/Sections/Humans.Users/Controllers/ProfileController.cs
  src/Sections/Humans.Users/Views/ProfileEmails/Emails.cshtml
  src/Sections/Humans.Users/Domain/ContactField.cs
  src/Humans.Base/Users/UserEmail.cs
  src/Sections/Humans.Users/Data/Configurations/**
-->
<!-- freshness:flag-on-change
  ContactField visibility model, UserEmail entity, per-field access logic, and Profile/Emails routes — review when ContactFieldService, UserEmailService, or related entities change.
-->

# Contact Fields with Granular Visibility

Members share phone and messaging details with audiences they choose. Email addresses use the separate [email-management journey](preferred-email.md); historical email contact rows are retained read-only until their owner explicitly removes them.

## User Stories

### US-10.1: Add Contact Fields
**As a** member
**I want to** add multiple contact methods to my profile
**So that** other members can reach me through my preferred channels

**Acceptance Criteria:**
- Can add multiple contact fields
- Choose from predefined types: Phone, Signal, Telegram, WhatsApp, Discord
- Can add "Other" type with custom label (e.g., Matrix, IRC)
- Each field has a value (the actual contact info)
- Phone and WhatsApp numbers must start with `+`, as must the emergency phone; the form names the field that is wrong
- Email addresses are managed separately via the Manage Emails page (`/Profile/Me/Emails`)
- Fields can be reordered

### US-10.2: Set Per-Field Visibility
**As a** member
**I want to** control who can see each contact field
**So that** I can share different information with different groups

**Acceptance Criteria:**
- Each field has independent visibility setting
- Visibility levels from most to least restrictive:
  - Board and admins
  - Coordinators + Board (coordinators and board)
  - My teams (members sharing a team with me)
  - All active members
- There is no default: the member must choose a level for each field, and a save without one is rejected

### US-10.3: View Contact Fields on Profile
**As a** member viewing another member's profile
**I want to** see their contact fields appropriate to my access level
**So that** I can reach them through their shared channels

**Acceptance Criteria:**
- Only shows fields I'm authorized to see
- Displays visibility icon indicating the restriction level
- Shows field type icon for quick recognition
- Fields ordered by member's preference

### US-10.4: Edit Contact Fields
**As a** member
**I want to** update or remove my contact fields
**So that** my contact information stays current

**Acceptance Criteria:**
- Can edit value, type, and visibility of current contact types
- Historical email contacts are read-only, preserve their visibility, and survive ordinary saves; the owner can explicitly select them for removal
- Can delete fields
- Can reorder fields
- Empty fields are automatically removed on save

## Functional contract

The rules are in [Users](../Users.md#invariants), types and limits in the [data model](../data-model.md#contactfield).

### Who sees what

The same levels apply to email addresses. The first line that fits the viewer decides:

| Viewer | Sees fields shared with |
|---|---|
| The owner, Board, Admin, Teams Admin, Consent Admin | Every level, Board and admins included |
| A coordinator of any team | Coordinators and Board, my teams, all active members |
| A member who shares a team with the owner | My teams, all active members |
| Any other active member | All active members |

Everybody is in the Volunteers team, so sharing that one does not count. An address with no level is hidden from all of them; admins see it only on the person's address page.

A profile offers the **Send message** button only when it shows no email address and the person accepts messages.
