---
name: "Capture a substitute before passing it to Returns"
description: "Don't call a substitute-creating helper inline inside another `.Returns(...)` — NSubstitute can't tell which 'last call' it attaches to. Capture to a local first."
---

```csharp
var userService = NewDbBackedUserService();
serviceProvider.GetService(typeof(IUserService)).Returns(userService);
```

Inline, it throws `CouldNotSetReturnDueToNoLastCallException`. This applies to any helper that wraps `Substitute.For<T>()` and configures `.Returns(...)`.

**Why:** NSubstitute remembers the last substitute call, and the helper's own configuration replaces the outer one.
