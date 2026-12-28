---
name: "Serialized types: attributes and stable names"
description: "System.Text.Json: `[JsonInclude]` on private setters, `[JsonConstructor]` on new types, `[JsonPolymorphic]`+`[JsonDerivedType]` on polymorphic ones; never rename a stored property."
---

- Class: private parameterless constructor with `[JsonConstructor]`; `[JsonInclude]` on private setters.
- Record: `[method: JsonConstructor]` on the declaration. Never a private parameterless constructor: the serializer picks it and binds nothing.
- Polymorphic base: `[JsonPolymorphic]` and one `[JsonDerivedType]` per type.
- **Never rename a property on a serialized type.** Stored JSON uses the old name, so the value comes back as the default and is lost. Adding a property, or a `[JsonIgnore]` computed one, is safe.

**Why:** each mistake loses data silently, with no error.
