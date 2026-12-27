namespace Humans.DemoData.Telling;

/// <summary>One text, by the language code of everybody who bothered to write it.</summary>
internal sealed class Texts() : Dictionary<string, string>(StringComparer.Ordinal);
