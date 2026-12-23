<!-- freshness:triggers
  src/Sections/Humans.Surveys/Services/SurveysEmails.cs
  src/Sections/Humans.Surveys/Services/SurveyService.cs
  src/Sections/Humans.Surveys/Services/SurveyDefinitionValidation.cs
  src/Sections/Humans.Surveys/Services/SurveyPreviewEmailService.cs
  src/Sections/Humans.Surveys/Views/SurveyAdmin/Builder.cshtml
-->
<!-- freshness:flag-on-change
  Custom invitation copy, fallback/localization, rendering or preview behavior changed.
-->

# Custom survey invitation email copy

Survey authors explain why a survey matters using an optional localized subject and Markdown message. Standard wording remains available independently for either blank field.

## Author and Recipient Journeys

- Write initial-invitation copy in the survey's default language and fill the other languages on the Translate page without replacing authored translations.
- Preview the typed draft through the builder's composer, or save and inspect the complete invitation using Preview email. Send a preview to yourself to inspect its delivered form.
- A recipient receives localized copy with Humans' greeting, survey heading, secure answer button and branded frame. Reminder copy remains standard.

## Functional Contract

- The subject is a single line of at most 200 characters per language; the message is at most 4,000.
- Copy is sent in the recipient's preferred language, falling back to the survey's default language. A blank field uses the standard wording.
- The message is sanitized Markdown. Links and `https://` images survive; scripts and other image sources do not.
- The greeting, survey title, answer button, sign-off and the notice that the link is personal are fixed. When the survey has a public link, the notice offers it for sharing.
- The builder's preview shows the unsaved message only. Preview email shows the whole saved invitation.

The [data model](../data-model.md) owns the two localized fields. [Email's composition contract](../../../Humans.Email/Docs/Email.md#concepts) owns the canonical branded wrapper and shared composer.

## Related Features

- [Survey Preview](survey-preview.md)
- [Intro Markdown](survey-intro-markdown.md)
- [nobodies-collective/Humans#1110](https://github.com/nobodies-collective/Humans/issues/1110)
