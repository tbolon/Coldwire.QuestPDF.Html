using QuestPDF.Fluent;

namespace Coldwire.QuestPDF.Html.Tests;

/// <summary>Snapshots visuels du profil LegacyIE (contenu inventé).</summary>
public class LegacySnapshotTests
{
    private static readonly HtmlRenderOptions Options = new() { ParseOptions = new HtmlParseOptions { Profile = HtmlProfile.LegacyIE } };

    private static void Check(string name, string html, float width = 320, float height = 140) =>
        SnapshotHelper.Verify(name, c => c.Html(html, Options), width, height);

    [Fact]
    public void Legacy_inline_aliases() =>
        Check(
            nameof(Legacy_inline_aliases),
            "<P>Texte <B>gras</B> <I>italique</I> <U>souligné</U> <S>barré</S> <STRIKE>barré</STRIKE> <DEL>supprimé</DEL>.</P>"
            + "<P>H<SUB>2</SUB>O et E = mc<SUP>2</SUP>, <B>mal <I>imbriqué</B> suite</I> normal.</P>");

    [Fact]
    public void Legacy_font_tag() =>
        Check(
            nameof(Legacy_font_tag),
            "<P><FONT SIZE=1>un</FONT> <FONT SIZE=2>deux</FONT> <FONT SIZE=3>trois</FONT> <FONT SIZE=4>quatre</FONT> <FONT SIZE=5>cinq</FONT> <FONT SIZE=6>six</FONT></P>"
            + "<P><FONT COLOR=red>rouge</FONT> <FONT COLOR=#336699>bleu acier</FONT> <FONT COLOR=00AA00 SIZE=+1>vert agrandi</FONT> <FONT FACE=\"Police Absente\" COLOR=gray>police absente</FONT></P>",
            height: 120);

    [Fact]
    public void Legacy_css_font_sizes() =>
        Check(
            nameof(Legacy_css_font_sizes),
            "<P>base <SPAN style=\"font-size:8px\">8px</SPAN> <SPAN style=\"font-size:14px\">14px</SPAN> <SPAN style=\"font-size:18pt\">18pt</SPAN></P>"
            + "<P>base <SPAN style=\"font-size:0.7em\">0.7em</SPAN> <SPAN style=\"font-size:150%\">150%</SPAN> <SPAN style=\"font-size:x-small\">x-small</SPAN> <SPAN style=\"font-size:x-large\">x-large</SPAN></P>"
            + "<P>imbriqué <SPAN style=\"font-size:150%\">1,5<SPAN style=\"font-size:150%\"> × 1,5</SPAN></SPAN></P>",
            height: 150);

    [Fact]
    public void Legacy_css_text_properties() =>
        Check(
            nameof(Legacy_css_text_properties),
            "<P><SPAN style=\"font-weight:bold\">gras</SPAN> <SPAN style=\"font-style:italic\">italique</SPAN> <SPAN style=\"text-decoration:underline\">souligné</SPAN> <SPAN style=\"text-decoration:line-through\">barré</SPAN></P>"
            + "<P><B>gras <SPAN style=\"font-weight:normal\">annulé</SPAN> regras</B></P>"
            + "<P><A href=\"https://example.test/\" style=\"text-decoration:none\">lien sans soulignement</A> et <A href=\"https://example.test/\">lien normal</A></P>",
            height: 120);

    [Fact]
    public void Legacy_colors() =>
        Check(
            nameof(Legacy_colors),
            "<P><SPAN style=\"color:#f00\">#f00</SPAN> <SPAN style=\"color:#008000\">#008000</SPAN> <SPAN style=\"color:Navy\">Navy</SPAN> <SPAN style=\"color:rgb(200,100,0)\">rgb()</SPAN></P>"
            + "<P><SPAN style=\"background-color:yellow\">fond jaune</SPAN> <SPAN style=\"background-color:#ccf;color:#003\">fond #ccf</SPAN></P>"
            + "<P>Refusées (noir) : <SPAN style=\"color:hsl(0,100%,50%)\">hsl</SPAN> <SPAN style=\"color:rgba(255,0,0,.5)\">rgba</SPAN> <SPAN style=\"color:windowtext\">windowtext</SPAN></P>",
            height: 120);

    [Fact]
    public void Legacy_alignment() =>
        Check(
            nameof(Legacy_alignment),
            "<CENTER>centré par center</CENTER>"
            + "<P ALIGN=right>à droite par align</P>"
            + "<DIV style=\"text-align:center\">centré par style</DIV>"
            + "<P style=\"text-align:justify\">Texte justifié qui occupe plusieurs lignes pour que la justification soit visible sur la largeur de la page.</P>"
            + "<P>à gauche par défaut</P>",
            height: 190);

    [Fact]
    public void Legacy_div_lines_are_tight_and_paragraphs_are_spaced() =>
        Check(
            nameof(Legacy_div_lines_are_tight_and_paragraphs_are_spaced),
            "<DIV>ligne div 1</DIV><DIV>ligne div 2</DIV><DIV>&nbsp;</DIV><DIV>ligne div 3 après ligne vide</DIV>"
            + "<P>paragraphe 1</P><P>paragraphe 2</P><P>&nbsp;</P><P>paragraphe 3</P>",
            height: 200);

    [Fact]
    public void Legacy_headings() =>
        Check(
            nameof(Legacy_headings),
            "<H1>Titre 1</H1><H2>Titre 2</H2><H3>Titre 3</H3><H4>Titre 4</H4><H5>Titre 5</H5><H6>Titre 6</H6><P>Corps de texte.</P>",
            height: 230);

    [Fact]
    public void Legacy_headings_follow_the_base_size() =>
        SnapshotHelper.Verify(
            nameof(Legacy_headings_follow_the_base_size),
            c => c.Html("<H2>Titre 2</H2><P>Corps de texte à 8 pt.</P>", new HtmlRenderOptions { DefaultFontSize = 8, ParseOptions = new HtmlParseOptions { Profile = HtmlProfile.LegacyIE } }),
            height: 80);

    [Fact]
    public void Legacy_blockquote() =>
        Check(
            nameof(Legacy_blockquote),
            "<P>Avant la citation.</P><BLOCKQUOTE>« Un bon repas se prépare à plusieurs. »<BR>— proverbe inventé<BLOCKQUOTE>Citation imbriquée.</BLOCKQUOTE></BLOCKQUOTE><P>Après la citation.</P>",
            height: 200);

    [Fact]
    public void Legacy_pre() =>
        Check(
            nameof(Legacy_pre),
            "<P>Avant.</P><PRE>Étape 1    mélanger\n  Étape 2    cuire\n\tindenté par tabulation</PRE><P>Après.</P>",
            height: 150);

    [Fact]
    public void Legacy_hr() =>
        Check(nameof(Legacy_hr), "<P>Au-dessus</P><HR WIDTH=50%><P>En dessous</P><HR><DIV>Fin</DIV>", height: 120);

    [Fact]
    public void Legacy_box_properties() =>
        Check(
            nameof(Legacy_box_properties),
            "<DIV style=\"background-color:#e8eef7;padding:6pt\">Fond bleu clair avec remplissage de 6 pt.</DIV>"
            + "<P style=\"margin-left:30px;background-color:#fff2cc;padding:3pt\">Marge gauche 30 px, fond jaune.</P>"
            + "<DIV style=\"width:50%;background-color:#e2f0d9;padding:3pt\">Largeur 50 %.</DIV>"
            + "<DIV style=\"width:150px;background-color:#fce4d6;padding:3pt\">Largeur 150 px.</DIV>",
            height: 230);

    [Fact]
    public void Legacy_sub_sup_in_context() =>
        Check(
            nameof(Legacy_sub_sup_in_context),
            "<P>Formule : NaHCO<SUB>3</SUB>, aire : 12 m<SUP>2</SUP>, note<SUP>1</SUP>.</P>",
            height: 60);

    [Fact]
    public void Legacy_style_does_not_leak_between_two_html_calls() =>
        SnapshotHelper.Verify(
            nameof(Legacy_style_does_not_leak_between_two_html_calls),
            c => c.Column(col =>
            {
                col.Item().Html("<P><B>Gras jamais fermé <SPAN style=\"color:red\">et rouge", Options);
                col.Item().Html("<P>Ce texte est normal.</P>", Options);
            }),
            height: 80);

    [Fact]
    public void Legacy_lists_with_styles() =>
        Check(
            nameof(Legacy_lists_with_styles),
            "<UL style=\"color:#336699\"><LI>Premier<LI style=\"font-weight:bold\">Deuxième en gras<LI>Troisième</UL><OL><LI><H4>Titre dans un item</H4></OL>",
            height: 130);

    [Theory]
    [InlineData("bulletin-quartier", 340, 330)]
    [InlineData("compte-rendu-atelier", 340, 400)]
    [InlineData("fiche-recette", 340, 300)]
    [InlineData("message-court", 340, 150)]
    [InlineData("couleurs-et-tailles", 340, 180)]
    [InlineData("liens-et-listes", 340, 200)]
    public void Legacy_corpus_documents(string name, float width, float height) =>
        Check("Legacy_corpus_" + name.Replace('-', '_'), LoadCorpus(name), width, height);

    private static string LoadCorpus(string name)
    {
        var assembly = typeof(LegacySnapshotTests).Assembly;
        string resource = assembly.GetManifestResourceNames().Single(n => n.EndsWith("." + name + ".html", StringComparison.Ordinal));
        using var reader = new StreamReader(assembly.GetManifestResourceStream(resource)!, System.Text.Encoding.UTF8);
        return reader.ReadToEnd();
    }
}
