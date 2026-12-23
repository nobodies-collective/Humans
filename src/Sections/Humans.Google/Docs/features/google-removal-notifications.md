<!-- freshness:triggers
  src/Sections/Humans.Google/**
  src/Sections/Humans.Google/Contracts/**
-->
<!-- freshness:flag-on-change
  Google account, resource-management or recipient journeys described below.
-->

# Google Removal Notifications

An unexplained access removal creates support work and can hide a sync mistake. Humans sends the affected mailbox a notice distinguishing lost access from cleanup of an old address. The [rules](#rules) below say who gets which notice.

## User Stories

### US-41.1: Understand lost access

As a recipient whose Google access was removed, I want to know which group or Drive resource was affected and why, so I can contact my team coordinator if the removal was wrong.

### US-41.2: Recognize secondary-address cleanup

As a recipient using another Google identity, I want to know which old address lost access and which address remains my current identity, so I can distinguish cleanup from losing my primary access.

### US-41.3: Read an actionable notice

As a recipient, I want the notice in my preferred supported language so I can act on it without translating it.

### US-41.4: Avoid notices for detached addresses

As someone who unlinked or renamed an address, I want removal notifications suppressed when Humans no longer has a verified owner for that address, so it does not send confusing messages to a detached mailbox.

## Rules

- A notice goes out only after Google confirms that the access was removed, and it goes to the address that lost it.
- Lowering a role sends no notice, including when only inherited access remains. Unlinking a resource sends none either.
- If no verified owner has that exact address, nothing is sent.
- If the owner's Google identity is a different address, the notice says an old address was cleaned up and names the current one. Otherwise it says which group or Drive item was lost and points to the team coordinator.
