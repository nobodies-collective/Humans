---
name: "Save the file first, delete the old one last"
description: "When changing file uploads or removals, save new bytes before publishing metadata and clean old files only after commit."
---

1. Write the new bytes.
2. Commit the metadata change (grouped in the owning repository's save) and its audit. If the upload fails, the old metadata stays.
3. Then delete superseded files with `CancellationToken.None`; log a cleanup failure without undoing the operation.

Keep the section's GDPR read gate even when an orphan file remains.

**Why:** database and filesystem can't roll back together, so a failure must leave an orphan file, never metadata pointing at a missing one.
