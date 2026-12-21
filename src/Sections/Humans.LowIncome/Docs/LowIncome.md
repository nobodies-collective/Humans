<!-- freshness:triggers
  src/Sections/Humans.LowIncome/**
-->
<!-- freshness:flag-on-change
  Who may give or remove a Low Income grant, and the source key it passes to Grants.
-->

# LowIncome

## Purpose

LowIncome is where somebody with little money gets a cheaper ticket. For the moment it is one page: an Admin gives a person the Low Income grant, or takes it away, and the grant decides their price when they buy.

**What good looks like.** The person gets the right price, hears about it at once, and the Board can see who gave the grant.

**Deliberate choices.** The page is a stand-in until the association has a real process for asking and deciding. Only an Admin may use it, because it says something private about a person and is worth money. It records no reason for giving the grant; a reason for removing it is optional, and the person sees it.

**Out of scope.** Keeping the grant, its audit entry and the notice to the person (Grants). What the price is (Tickets). Collecting proof of income.

## Invariants

- **LowIncome-1.** Only an Admin gives or removes a Low Income grant.
- **LowIncome-2.** A grant can be given or removed only while the Low Income program is open.
- **LowIncome-3.** When the page says a grant was given or removed, the person really holds it, or no longer does.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Admin | Gives or removes a person's Low Income grant |
| Grants Admin, Admin | Open and close the Low Income program, in Grants |

## Negative Access Rules

- Board, Users Admin, Grants Admin and program managers **cannot** open the page or give a grant from it.

## Concepts

- **Low Income grant**: a grant of the one open Grants program with source key `low-income`.

## Triggers

- Giving or removing a grant is audited by Grants, with the Admin's name, and the person is told.

## Architecture

**Owning services:** `LowIncomeService`
**Owned tables:** none; the grant is Grants'
**Caching:** none

It has no public interface. Its one page is `/LowIncome/Admin`, in the admin menu as Low Income, Grants. The service checks for Admin itself, besides the page.

## Reference

- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which other sections it uses
- [Grants](../../Humans.Grants/Docs/features/grants.md)
