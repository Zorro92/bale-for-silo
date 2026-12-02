using Bale.Core.Detail;
using Bale.Xbox.Services;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;

namespace Bale.Xbox.Controls;

/// <summary>Title art, facts, synopsis and credits shared by landing and Detail.</summary>
public sealed partial class TitleBlock : UserControl
{
    private bool _compact;
    private bool _defaultLanding;

    public TitleBlock() => InitializeComponent();

    internal Grid TitleContainer => TitleSlot;
    internal StackPanel HeadingGroup => TextTitle;
    internal TextBlock Heading => TitleText;
    internal Image Logo => TitleLogo;
    internal TextBlock Overview => Synopsis;
    internal TextBlock Credit => CreditLine;

    internal void UseCompactLayout()
    {
        _compact = true;
        MinHeight = DetailFirstScreenLayout.TitleBlockHeight;
        Editorial.VerticalAlignment = VerticalAlignment.Top;
        TitleSlot.Height = DetailFirstScreenLayout.LogoHeight;
        TitleSlot.MaxWidth = DetailFirstScreenLayout.TitleWidth;
        TitleLogo.MaxHeight = DetailFirstScreenLayout.LogoHeight;
        TitleLogo.MaxWidth = DetailFirstScreenLayout.TitleWidth;
        Metadata.Margin = new Thickness(0, DetailFirstScreenLayout.EditorialGap, 0, 0);
        Metadata.Spacing = DetailFirstScreenLayout.MetadataGap;
        Synopsis.Margin = new Thickness(0, DetailFirstScreenLayout.EditorialGap, 0, 0);
        Synopsis.Width = DetailFirstScreenLayout.SynopsisWidth;
        // Let the credit follow the actual text. Any spare room belongs to the fixed strip anchor.
        Synopsis.Height = double.NaN;
        CreditLine.Margin = new Thickness(0, DetailFirstScreenLayout.CreditGap, 0, 0);
        CreditLine.Height = DetailFirstScreenLayout.CreditHeight;
    }

    internal void UseDefaultLandingLayout()
    {
        _defaultLanding = true;
        Editorial.Spacing = 6;
        TitleSlot.Height = double.NaN;
        TitleSlot.HorizontalAlignment = HorizontalAlignment.Stretch;
        TextTitle.VerticalAlignment = VerticalAlignment.Center;
        TitleText.Style = null;
        TitleText.FontSize = 37.8;
        TitleText.FontWeight = Windows.UI.Text.FontWeights.Black;
        TitleText.LineHeight = 43.5;
        TitleText.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
        TitleText.TextWrapping = TextWrapping.Wrap;
        TitleText.MaxLines = 2;
        TitleText.TextTrimming = TextTrimming.CharacterEllipsis;
        TitleLogo.MaxHeight = double.PositiveInfinity;
        TitleLogo.MaxWidth = 440;
        TitleLogo.VerticalAlignment = VerticalAlignment.Stretch;
        Metadata.Margin = new Thickness(0);
        Metadata.Spacing = 4;
        Synopsis.Margin = new Thickness(0);
        Synopsis.Height = double.NaN;
        Synopsis.Width = double.NaN;
        Synopsis.MaxWidth = 390;
        Synopsis.FontSize = 13.8;
        Synopsis.LineHeight = 18.6;
        Synopsis.MaxLines = 2;
        Synopsis.Foreground = new SolidColorBrush(Color.FromArgb(0xBF, 0xED, 0xED, 0xED));
        CreditLine.Margin = new Thickness(0, -4, 0, 0);
        CreditLine.Height = 20;
        CreditLine.FontSize = 12;
        CreditLine.Foreground = new SolidColorBrush(Color.FromArgb(0xB3, 0xED, 0xED, 0xED));
        CreditLine.FontWeight = Windows.UI.Text.FontWeights.Normal;
    }

    internal void SetOverview(string? overview)
    {
        Synopsis.Text = overview ?? string.Empty;
        if (_compact)
            Synopsis.Visibility = string.IsNullOrWhiteSpace(overview) ? Visibility.Collapsed : Visibility.Visible;
    }

    internal void SetTitle(string title, string? episodeTitle = null)
    {
        var (heading, subtitle) = DetailTitle.Split(title);
        TitleText.Text = heading.ToUpperInvariant();
        if (episodeTitle is not null)
        {
            SubtitleText.Text = episodeTitle;
            SubtitleText.Foreground = new SolidColorBrush(Color.FromArgb(0xF0, 0xFF, 0xFF, 0xFF));
            SubtitleText.CharacterSpacing = 0;
        }
        else
        {
            SubtitleText.Text = subtitle?.ToUpperInvariant() ?? string.Empty;
            SubtitleText.ClearValue(TextBlock.ForegroundProperty);
            SubtitleText.ClearValue(TextBlock.CharacterSpacingProperty);
        }

        SubtitleSlot.Visibility = SubtitleText.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        if (_compact)
        {
            TitleText.MaxLines = SubtitleSlot.Visibility == Visibility.Visible ? 1 : 2;
            TitleText.TextTrimming = TextTrimming.CharacterEllipsis;
            SubtitleText.TextTrimming = TextTrimming.CharacterEllipsis;
        }
    }

    internal void AttachTitleShadows()
    {
        AttachTitleShadow(TitleText, TitleShadow);
        AttachTitleShadow(SubtitleText, SubtitleShadow);
    }

    private static void AttachTitleShadow(TextBlock text, FrameworkElement host)
    {
        // TvDetailHero.kt's heroDisplayHero shadow is in px, not dp: Android TV density 2
        // halves blur 16 / y 4 to blur 8 / y 2 on Bale's dp-equivalent canvas.
        // A text alpha mask keeps black @ 0.55 on the glyphs, not a rectangular title slot.
        UiShadow.Attach(host, text, new UiShadow.Settings(Colors.Black, 0.55f, 8, 2));
    }

    /// <summary>
    /// TvDetailHero.MetadataRow / TvFactsRow: the outlined content-rating chip leads, then facts,
    /// external ratings and the type and genres, with dots between them. Built in code: resources
    /// can't be read from code under AOT.
    /// </summary>
    internal void SetMetadata(string? contentRating, IReadOnlyList<string> facts, IReadOnlyList<DisplayRating> ratings, IReadOnlyList<string> trailing)
    {
        var textColor = _defaultLanding ? Color.FromArgb(0xBF, 0xED, 0xED, 0xED) : Color.FromArgb(0xE0, 0xFF, 0xFF, 0xFF);
        var dotColor = _defaultLanding ? textColor : Color.FromArgb(0x73, 0xFF, 0xFF, 0xFF);
        Metadata.Children.Clear();
        if (contentRating is not null)
        {
            Metadata.Children.Add(Chip(contentRating));
        }

        var tokens = 0;
        void Add(UIElement token)
        {
            if (tokens++ > 0)
            {
                Metadata.Children.Add(Fact("·", dotColor));
            }

            Metadata.Children.Add(token);
        }

        foreach (var fact in facts)
        {
            Add(Fact(fact, textColor));
        }

        foreach (var rating in ratings)
        {
            Add(RatingMark.Build(rating, 12));
        }

        foreach (var token in trailing)
        {
            Add(Fact(token, textColor));
        }
    }

    private TextBlock Fact(string text, Color color) => new()
    {
        Text = text,
        FontSize = 12,
        FontWeight = Windows.UI.Text.FontWeights.Medium,
        Foreground = new SolidColorBrush(color),
        VerticalAlignment = VerticalAlignment.Center,
        TextTrimming = _defaultLanding ? TextTrimming.CharacterEllipsis : TextTrimming.None,
    };

    /// <summary>TvDetailHero.RatingChip: 0.75 px white @ 70% outline, 2.5 px corners.</summary>
    private Border Chip(string text) => new()
    {
        BorderBrush = new SolidColorBrush(Color.FromArgb(0xB3, 0xFF, 0xFF, 0xFF)),
        BorderThickness = new Thickness(0.75),
        CornerRadius = new CornerRadius(2.5),
        Padding = _defaultLanding ? new Thickness(6, 1, 6, 1) : new Thickness(6, 1.5, 6, 1.5),
        Margin = new Thickness(0, 0, _defaultLanding ? 4 : 0, 0),
        VerticalAlignment = VerticalAlignment.Center,
        Child = new TextBlock
        {
            Text = text,
            FontSize = _defaultLanding ? 9.5 : 9,
            FontWeight = _defaultLanding ? Windows.UI.Text.FontWeights.SemiBold : Windows.UI.Text.FontWeights.Black,
            CharacterSpacing = 30,
            Foreground = new SolidColorBrush(Colors.White),
        },
    };
}
