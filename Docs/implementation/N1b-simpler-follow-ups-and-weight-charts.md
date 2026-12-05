# N1b: weekly follow-ups without the coming weeks, and weight charts

Second slice of [N1](N1-nutrition-changes-plan.md), approved 5 Dec 2026 with the recommended choices: the chart's time runs left to right in both languages, and doctors view nutrition but don't record weeks.

**No database changes.** Old plans stay in the database; nothing is deleted.

## What changes

| Where | Before (M4d) | Now |
|---|---|---|
| **Record / Edit week** | A *Plan for the coming weeks* section: one block of items per remaining week | **Gone.** *Given this week* starts from the package's items for the week, ticked; the doctor unticks, adjusts and adds items as before |
| **Saving a week** | Saved the coming weeks' plan | Saves no plan. A plan saved before this change is left as it is |
| **Starting a week** | Started from the plan once one existed | Starts from the package. If a plan was saved before this change for **that** week, it's used for it, once, so nothing a nutritionist planned is lost |
| **Enrollment page** | Four week boxes, with *Not recorded yet* and *Planned:* for the weeks to come | Only the **recorded** weeks, or *No weeks recorded yet*. *Record week N* stays at the top |
| **A week's follow-up page** | — | New **Weight progress** card: the weight at each week of this enrollment up to that week, and the change, e.g. *−1 kg since week 1* |
| **Patient → Nutrition tab** | — | **Weight progress** under the enrollments: every recorded weight across all enrollments, by date. When there's more than one enrollment, a dashed line marks the start of each |

### The chart

- **Drawn on the server as a picture (SVG).** There's no chart library or script, it works offline, and it prints. Its colours come from the design tokens.
- **Time runs left to right** in Arabic too, as on most medical charts. Labels and numbers use Western digits, like the rest of the app.
- **Scale:** between round weights, 1 kg beyond the lowest and highest. It always spans at least 4 kg, so a 0.2 kg change doesn't look like a big drop.
- **At most about eight time labels.** Every weight is still a point: hovering over a point shows its date or week and weight.
- **Accessibility:** screen readers get a summary as the picture's name (*Weight from 80 kg to 77 kg across 3 weighings.*) and a table of the values.
- **With fewer than two weights,** the card says *The chart appears after two weekly weights.*

## Files

- **Application:**
  - `DTOs/Nutrition/WeeklyFollowUpDto.cs`: the planned-item form fields are removed;
  - `PatientEnrollmentDto.cs`: the plan list is removed;
  - `Services/NutritionService.cs`: saving no longer writes a plan; the form starts from the package, or an earlier plan for that week; the plan checks are removed.
- **Web:**
  - `Components/WeightChart.cs` (**new**) and `Views/Shared/_WeightChart.cshtml` (**new**);
  - `Views/Nutrition/RecordFollowUp.cshtml`, `EnrollmentDetails.cshtml`, `FollowUpDetails.cshtml`, `Views/Patients/_PatientNutrition.cshtml`;
  - `wwwroot/js/followup-items.js`: the plan code is removed;
  - `wwwroot/css/site.css`: chart styles, from tokens; the plan styles are removed;
  - `Resources/SharedResource.ar.resx`: 9 new texts, 8 plan texts removed.
- **Tests:**
  - `Web/WeightChartTests.cs` (**new**): fewer than two weights, left to right, the scale, the signed change, the decimal point under Arabic, and enrollment starts;
  - `Application/PlanAndExtraItemsTests.cs`, rewritten: the form starts from the package; saving writes no plan; an earlier plan is still used and kept; invalid given items are refused;
  - the browser test: no plan section; the enrollment page lists only recorded weeks; the chart message after week 1; week 2 shows the chart with *−1 kg since week 1*; the Nutrition tab shows the chart. The new screens are checked for accessibility in English and Arabic at all three widths.

## Run it

```
.\.assessment\slice.ps1 -Branch feature/n1b-follow-ups-and-weight-charts -Message 'N1b: no coming-weeks plan on follow-ups; weight charts on the week page and the Nutrition tab'
```

## Manual check

1. **Record week:** there's no *Plan for the coming weeks*, and this week's package items start ticked.
2. **Enrollment page:** only the recorded weeks are listed.
3. **Weight chart:**
   - With one week recorded, the week's page says the chart appears after two weekly weights.
   - Record another week with a different weight. The week's page shows the line and the change since week 1.
4. **Patient → Nutrition tab:** the chart shows every recorded weight by date.
5. **Arabic:** the texts are in Arabic, and the chart still runs left to right.
6. **Print** a week's page (Ctrl+P). The chart prints.
7. **An enrollment with a plan saved earlier:** its next week starts from that plan.

## Live site

No database update. Publish, then start the site.

## Rollback

Revert the PR's merge commit. Saved plans were never deleted, so the older version shows them again.
