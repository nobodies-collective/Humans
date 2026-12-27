<!-- freshness:triggers
  src/Sections/Humans.Tickets/Services/Forecast/**
  src/Sections/Humans.Tickets/Jobs/TicketForecastJob.cs
  src/Sections/Humans.Tickets/Controllers/TicketForecastController.cs
-->
<!-- freshness:flag-on-change
  What the shared forecast shows, how the range is calculated, or how a range set by hand behaves.
-->

# Attendance forecast

Other organisers ask how sales are going. A bare count alarms them early on, when few tickets sold is normal. The forecast shows the range the final number of people is expected to fall in, which narrows as sales go on.

## Operator journeys

- The ticketing team opens an event's forecast from Ticket sales and sends the link of the public page. It needs no sign-in.
- When the team knows better than the calculation, it sets the range by hand. That range shows every day until the team removes it.

## Rules

- A day is added every night from the opening of general sales, or the first ticket sold if that is earlier, until the gates open. A cancelled event gets no more days.
- People are counted by tickets held: adults, children and companions. Voided and resold tickets do not count.
- The public page shows the expected range only, rounded to hundreds: the calculation is public, so exact numbers would give the tickets sold away. Tickets sold are internal: their line and column are on the administration page alone.
- A range never ends below the tickets already sold, also when set by hand.
- Setting or removing a range changes today and the days after it, never an earlier day.

## The calculation

`SalesWindowForecastModel` divides the tickets sold by the largest and the smallest share of all sales that could be done by now, and caps the result at the event's capacity. With `t` the part of the sales window that has passed:

| | Share already sold | Meaning |
|---|---|---|
| Lowest number | the greater of 0.25 and t^(2/3) | People buy early |
| Highest number | t² | People buy late |

On the first day the range is 1 to capacity. With a capacity of 3000, 100 tickets sold 20 days into a 150-day window give about 380 to 3000. The range is an assumption about how people buy, not a statistical confidence interval.

The curves are guesses until sales of earlier years are loaded. A model that reads the two shares from those years replaces this one: implement `ITicketForecastModel` with a new key and register it in `Section.cs`. Days already on the chart keep their numbers and the key of the model that made them.
