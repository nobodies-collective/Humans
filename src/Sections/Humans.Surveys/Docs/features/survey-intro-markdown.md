<!-- freshness:triggers
  src/Sections/Humans.Surveys/Views/SurveyAdmin/Builder.cshtml
  src/Sections/Humans.Surveys/Views/Survey/Intro.cshtml
  src/Sections/Humans.Surveys/Controllers/SurveyAdminController.cs
  src/Sections/Humans.Surveys/Services/SurveyService.cs
-->
<!-- freshness:flag-on-change
  Intro authoring, localized editor refresh, translation or sanitized rendering changed.
-->

# Survey intro Markdown

Authors use paragraphs, emphasis, links and lists to make introductory copy readable before respondents start answering.

## Author and Respondent Journeys

- Write the intro in the survey's default language through the shared Markdown editor.
- Fill the other languages on the Translate page, then review the generated Markdown, especially links.
- Inspect the intro in protected preview and in the respondent flow. Existing plain-text intros continue to read as ordinary paragraphs.

## Functional Contract

The intro is stored as raw Markdown and sanitized when shown. Question help text works the same way. Titles, prompts, answer labels and thank-you copy are plain text.

Machine translation fills only blank languages and may damage Markdown punctuation, so the author reviews it. What happens to translations when the original text changes is in [Surveys invariants](../Surveys.md#invariants).

## Related Features

- [Information Blocks](survey-information-blocks.md)
- [Invitation Email Copy](survey-invitation-email-copy.md)
- [Survey Preview](survey-preview.md)
