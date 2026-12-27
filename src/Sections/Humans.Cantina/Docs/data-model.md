<!-- freshness:triggers
  src/Sections/Humans.Cantina/Domain/**
  src/Sections/Humans.Cantina/Data/Configurations/**
-->
<!-- freshness:flag-on-change
  The table Cantina owns and what its fields mean: review when the entity or its EF configuration changes.
-->

# Cantina data model

The rules are in [Cantina.md](Cantina.md).

## DietaryProfile

**Table:** `cantina_dietary_profiles`

| Property | Type | Notes |
|----------|------|-------|
| UserId | Guid | PK; the member (scalar only) |
| DietaryPreference | string? | Max 200; Omnivore, Vegetarian, Vegan, Pescatarian or Other. One of these means answered |
| DietaryPreferenceOtherText | string? | Max 500; only with "Other" |
| Allergies | List&lt;string&gt; | jsonb; Peanut, Tree nut, Dairy, Egg, Shellfish, Wheat/Gluten, Soy, Sesame, Other |
| AllergyOtherText | string? | Max 500; only with "Other" |
| Intolerances | List&lt;string&gt; | jsonb; Lactose, Gluten, Histamine, Other |
| IntoleranceOtherText | string? | Max 500; only with "Other" |
| DeclinedToAnswer | bool? | True when the member chose not to answer |
| UpdatedAt | Instant | |
