namespace DeskCells;

/// <summary>
/// Which installed fonts a label may use. DeskCells ships no fonts, but office suites install some whose owners sell them separately,
/// limit them to the suite, or publish no terms. Those are not offered.
/// </summary>
internal static class LabelFonts
{
    public const string Default = "Segoe UI";

    private static readonly string[] RestrictedPrefixes =
    [
        "HY",   // HanYang: HYGothic-Extra, HYHeadLine-Medium, HyhwpEQ...
        "KBFG", // KB Financial Group's corporate typeface.
    ];

    private static readonly HashSet<string> Restricted = new(StringComparer.OrdinalIgnoreCase)
    {
        // Human Computer. Not by the prefix 휴먼, because 휴먼범석체 is free.
        "Ami R", "Expo M", "Headline R", "Magic R", "MoeumT R", "Pyunji R", "Yet R",
        "휴먼아미체", "휴먼엑스포", "휴먼둥근헤드라인", "휴먼매직체", "휴먼모음T", "휴먼편지체", "휴먼옛체",
        // For Hancom's own products, or handed out on request only.
        "Haan Wing2", "Hancom Gothic", "한컴 고딕", "HancomEQN", "NewJumja",
    };

    public static bool IsAllowed(string name) =>
        !Restricted.Contains(name) && !RestrictedPrefixes.Any(p => name.StartsWith(p, StringComparison.OrdinalIgnoreCase));

    /// <summary>The names to offer, in order.</summary>
    public static List<string> Offered(IEnumerable<string> installed) => [.. installed.Where(IsAllowed).Order()];
}
