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
    public const double CreditGap = 2; // Marquee's 6 epx spacing plus its -4 epx credit margin.
    public const double CreditHeight = 20;
    // Allow a fully occupied title block to hold three 15.1 epx synopsis lines. The credit
    // follows the natural synopsis height and the strip starts at the end of this reserved band.
    public const double TitleBlockHeight = 182;
    public const double StripGap = 4;
    public const double VideoDetailsHeight = 22;
    public const double LandingRowsTop = LandingTitleTop + TitleBlockHeight + StripGap + VideoDetailsHeight + 4;
    public const double SeriesActionsGap = 13;
    public const double EpisodesTopGap = 7;
    public const double RailVerticalInset = 6;
}
