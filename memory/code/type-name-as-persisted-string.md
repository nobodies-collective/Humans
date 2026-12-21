---
name: "Renaming a type can break stored data and translations"
description: "Before renaming a type, grep for `nameof(T)` written to a DB column and `Enum_{TypeName}_*` resx keys — pin the persisted one as a const, rename the resx keys with the type."
---

Both break silently, on a green build:

- **Stored** (audit `SubjectType` written as `nameof(T)`): old rows become unreachable. Pin a const with the existing value and point tests at it, as Store's `AuditSubjectTypes.cs` does. Never rewrite old rows.
- **Key-forming** (`Enum_{TypeName}_{Value}`): translations fall back to English. Rename the keys in every culture in the same commit.

```bash
grep -rn 'nameof(<Type>' src/
grep -rn --include='*.resx' 'Enum_<Type>' src/
```
