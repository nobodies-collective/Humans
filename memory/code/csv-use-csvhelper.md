---
name: "All CSV goes through CsvHelper"
description: "ALL CSV reads/writes go through CsvHelper via the shared `HumansCsv` config — never hand-rolled splitting/quoting/escaping or `string.Split(',')`."
---

- **Write:** `HumansCsv.WriteBytes(csv => …)`: BOM, invariant culture, quoting and injection escaping.
- **Read:** `CsvReader.FromText(text, HumansCsv.ReadConfig())`: detects the delimiter (Spanish Excel saves semicolons) and forgives header case.
- **Round-trip files** share one `[CsvRecord]` type between writer and parser, with `Injection = CsvInjection.None` on the write side, or escaping comes back as data.

Tweak options at the call site. The only allowed package is exactly `CsvHelper`; look-alikes are malicious.

**Why:** hand-rolled versions diverged and most lacked injection escaping.
