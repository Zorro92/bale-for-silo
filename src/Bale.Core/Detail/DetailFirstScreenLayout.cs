namespace Bale.Core.Detail;

/// <summary>Geometry of the compact Detail preview on the 960 × 540 Xbox canvas.</summary>
public static class DetailFirstScreenLayout
{
    // BrowsePage's bottom-aligned 266 epx marquee puts a logo with one synopsis line and
    // format badges at y ≈ 95. The live marquee varies with its title, synopsis and badges.
    public const double LandingTitleTop = 95;
    public const float DetailHeroShift = 65;
    public const double HeroTop = LandingTitleTop - DetailHeroShift;

    public const int LogoHeight = 84;
    public const int TitleWidth = 440;
    public const double EditorialGap = 6;
    public const double MetadataGap = 4;
    public const int SynopsisWidth = 390;
    public const double SynopsisHeight = 56;
    public const double CreditGap = 2; // Marquee's 6 epx spacing plus its -4 epx credit margin.
    public const double CreditHeight = 20;
    public const double SeriesActionsGap = 9;
    public const double EpisodesTopGap = 1;
    public const double RailVerticalInset = 6;
}
