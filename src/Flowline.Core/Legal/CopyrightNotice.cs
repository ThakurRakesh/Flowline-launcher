namespace Flowline.Core.Legal;

/// <summary>
/// Summary: The copyright notice text and the "must it show?" rule, with no UI types.
/// Working: <see cref="Version"/> is raised whenever the text changes; the launcher saves the version the user accepted in
/// <see cref="LauncherSettings.AcceptedCopyrightVersion"/> and asks <see cref="MustShow"/> when the home screen starts.
/// Purpose: One plain, unit-tested place for the notice that the launcher's copyright screen shows once on first launch.
/// </summary>
public static class CopyrightNotice
{
    /// <summary>
    /// Summary: Version of the notice text.
    /// Working: Compared with the accepted version in the settings; a higher number shows the screen again.
    /// Purpose: Lets the owner ask every user again after changing the terms.
    /// </summary>
    public const int Version = 1;

    /// <summary>
    /// Summary: The owner line.
    /// Working: Shown first on the copyright screen and checked by the tests.
    /// Purpose: States who owns the launcher.
    /// </summary>
    public const string OwnerLine = "Copyright (c) 2026 Rakesh Kumar. All rights reserved.";

    /// <summary>
    /// Summary: The notice as separate paragraphs.
    /// Working: The copyright screen shows one paragraph per text block in a scrolling area.
    /// Purpose: Describes this launcher's own features and what a user may and may not do.
    /// </summary>
    public static readonly string[] Paragraphs =
    {
        OwnerLine,
        "Flowline is proprietary software. Its code, design, themes and live backgrounds, the wave alphabet, app search with " +
        "calculator and unit converter, on-device suggestions, Usage Breaker, widgets and the encrypted settings backup belong to Rakesh Kumar.",
        "You may: install Flowline on devices you own, use it as your home screen for your own personal, non-commercial use, " +
        "and back up and restore your own settings.",
        "You may not: copy, modify, redistribute, rent, sell or publish Flowline or any part of it; decompile or reverse engineer it; " +
        "get around its integrity check or settings encryption; or remove this notice - unless Rakesh Kumar gives written permission.",
        "Third-party parts keep their own licences: the DM Sans, Lexend, Poppins, Space Grotesk and Cormorant fonts " +
        "(SIL Open Font License) and the .NET for Android runtime (MIT).",
        "Flowline works offline. Your apps, usage and settings stay on this device.",
        "Press Accept to agree and use Flowline. Exit opens your phone's home app settings so you can pick another home screen.",
    };

    /// <summary>
    /// Summary: The whole notice as one text.
    /// Working: Joins <see cref="Paragraphs"/> with blank lines.
    /// Purpose: Used by tests and anywhere the notice is needed as one string.
    /// </summary>
    public static string FullText => string.Join("\n\n", Paragraphs);

    /// <summary>
    /// Summary: Tells whether the copyright screen must be shown.
    /// Working: True when nothing was accepted yet (0 or less) or the accepted version is older than <see cref="Version"/>.
    /// Purpose: The one rule the launcher and the tests use.
    /// </summary>
    /// <param name="acceptedVersion">Version the user accepted last time, 0 if never.</param>
    public static bool MustShow(int acceptedVersion) => acceptedVersion < Version;
}
