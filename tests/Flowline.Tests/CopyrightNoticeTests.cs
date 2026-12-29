using Flowline.Core;
using Flowline.Core.Legal;
using Flowline.Core.Settings;

namespace Flowline.Tests;

/// <summary>
/// Summary: Unit tests for <see cref="CopyrightNotice"/> and its saved setting.
/// Working: Calls the plain rule, reads the text and round-trips the settings JSON; no Android types are used.
/// Purpose: Guards the launcher's copyright gate.
/// </summary>
public class CopyrightNoticeTests
{
    /// <summary>Summary: Nothing accepted yet. Working: MustShow on fresh settings. Purpose: First launch shows the notice.</summary>
    [Fact]
    public void Shows_when_nothing_accepted()
    {
        Assert.True(CopyrightNotice.MustShow(0));
        Assert.True(CopyrightNotice.MustShow(SettingsStore.Load(null).AcceptedCopyrightVersion));
    }

    /// <summary>Summary: Current version accepted. Working: MustShow(Version). Purpose: The notice shows only once.</summary>
    [Fact]
    public void Hides_after_current_version_accepted() => Assert.False(CopyrightNotice.MustShow(CopyrightNotice.Version));

    /// <summary>Summary: Older version accepted. Working: MustShow(Version - 1). Purpose: A raised notice version asks again.</summary>
    [Fact]
    public void Shows_again_when_version_is_raised() => Assert.True(CopyrightNotice.MustShow(CopyrightNotice.Version - 1));

    /// <summary>Summary: Accepted version survives save/load. Working: Settings JSON round trip. Purpose: Accept is remembered.</summary>
    [Fact]
    public void Accepted_version_is_saved_with_settings()
    {
        var s = SettingsStore.Load(null);
        s.AcceptedCopyrightVersion = CopyrightNotice.Version;
        var back = SettingsStore.Load(SettingsStore.Save(s));
        Assert.False(CopyrightNotice.MustShow(back.AcceptedCopyrightVersion));
    }

    /// <summary>Summary: Owner line. Working: Looks for the exact text. Purpose: The notice names the owner.</summary>
    [Fact]
    public void Owner_line_present() =>
        Assert.Contains("Copyright (c) 2026 Rakesh Kumar. All rights reserved.", CopyrightNotice.FullText);

    /// <summary>Summary: Third-party licences. Working: Looks for the font licence. Purpose: Third parties keep their licences.</summary>
    [Fact]
    public void Third_party_licences_listed()
    {
        Assert.Contains("SIL Open Font License", CopyrightNotice.FullText);
        Assert.Contains("keep their own licences", CopyrightNotice.FullText);
    }

    /// <summary>Summary: No company branding. Working: Case-insensitive search. Purpose: ZARQEV must not appear.</summary>
    [Fact]
    public void No_zarqev_branding() =>
        Assert.DoesNotContain("zarqev", CopyrightNotice.FullText, StringComparison.OrdinalIgnoreCase);
}
