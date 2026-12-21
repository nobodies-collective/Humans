<!-- freshness:triggers
  src/Sections/Humans.Surveys/Services/SurveyService.cs
  src/Sections/Humans.Surveys/Services/SurveyDefinitionValidation.cs
  src/Sections/Humans.Surveys/Views/SurveyAdmin/Builder.cshtml
  src/Sections/Humans.Surveys/Views/Shared/_SurveyQuestions.cshtml
  src/Sections/Humans.Surveys/Domain/SurveyInformationImage.cs
-->
<!-- freshness:flag-on-change
  Information authoring, public image lifecycle or respondent/preview rendering changed.
-->

# Survey Information Blocks

Authors place evidence immediately before a question, such as forecasts before an event-date choice, rather than relying on an introduction shown on an earlier screen. Requested in nobodies-collective/Humans#1119.

## Author and Respondent Journeys

- Insert an Information item among the questions, place it on the appropriate page and move it within that page.
- Write a localized heading and Markdown, add labelled images with alt text, and review the public-URL warning before uploading.
- A respondent reads the context and switches among images before continuing. Without JavaScript, the images remain available as a vertical list.
- Rehearse the same content through protected preview. Information items follow visibility/navigation rules while asking for no answer.

## Functional Contract

- An Information item needs Markdown or at least one image, and is never required.
- It holds up to five images, each JPEG, PNG or WebP and at most 10 MB, with a label and alt text.
- Images are public: anyone with the URL can open them.
- A replaced image gets a new file, and saved surveys keep their old files, because another open editor may still refer to them. Files from a refused save are deleted. After a failed database save they are deleted only once a fresh read confirms the survey does not exist.

[Surveys invariants](../Surveys.md#invariants) owns the show-if rules. The [data model](../data-model.md) owns the bounded image collection. Information is included in definition snapshots but omitted from answer aggregates and response-export columns.

## Related Features

- [Intro Markdown](survey-intro-markdown.md)
- [Survey Preview](survey-preview.md)
