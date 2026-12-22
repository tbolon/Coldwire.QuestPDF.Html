using QuestPDF.Fluent;

namespace Coldwire.QuestPDF.Html.Tests;

/// <summary>Snapshots visuels des tables du profil LegacyIE (contenu inventé).</summary>
public class TableSnapshotTests
{
    private static readonly HtmlRenderOptions Options = new() { ParseOptions = new HtmlParseOptions { Profile = HtmlProfile.LegacyIE } };

    private static void Check(string name, string html, float width = 320, float height = 140) =>
        SnapshotHelper.Verify(name, c => c.Html(html, Options), width, height);

    [Fact]
    public void Table_simple() =>
        Check(
            nameof(Table_simple),
            "<P>Avant</P><TABLE><TR><TD>Pommes</TD><TD>Poires</TD></TR><TR><TD>Cerises</TD><TD>Prunes</TD></TR></TABLE><P>Après</P>",
            height: 110);

    [Fact]
    public void Table_colspan_rowspan() =>
        Check(
            nameof(Table_colspan_rowspan),
            "<TABLE BORDER=1 CELLPADDING=3 WIDTH=\"100%\"><TR><TD ROWSPAN=2>Zone A</TD><TD COLSPAN=2>Titre commun</TD></TR>"
            + "<TR><TD>b1</TD><TD>b2</TD></TR><TR><TD COLSPAN=3>Pied sur trois colonnes</TD></TR>"
            + "<TR><TD>x</TD><TD>y</TD></TR></TABLE>",
            height: 130);

    [Fact]
    public void Table_borders_and_backgrounds() =>
        Check(
            nameof(Table_borders_and_backgrounds),
            "<TABLE BORDER=2 CELLPADDING=4 BGCOLOR=\"#EEF4FF\" WIDTH=\"100%\"><TR BGCOLOR=\"#FFE9B0\"><TD>Ligne jaune</TD><TD BGCOLOR=red><FONT COLOR=white>Cellule rouge</FONT></TD></TR>"
            + "<TR><TD>Fond du tableau</TD><TD STYLE=\"background-color:#C8F0C8\">Fond par style</TD></TR></TABLE>"
            + "<BR><TABLE BORDER=0 CELLPADDING=4><TR><TD>sans</TD><TD>bordure</TD></TR></TABLE>",
            height: 150);

    [Fact]
    public void Table_header_cells() =>
        Check(
            nameof(Table_header_cells),
            "<TABLE BORDER=1 CELLPADDING=3 WIDTH=\"100%\"><THEAD><TR><TH>Article</TH><TH>Quantité</TH></TR></THEAD>"
            + "<TBODY><TR><TD>Crayons</TD><TD ALIGN=right>12</TD></TR><TR><TD>Gommes</TD><TD ALIGN=right>3</TD></TR></TBODY>"
            + "<TFOOT><TR><TH ALIGN=left>Total</TH><TD ALIGN=right>15</TD></TR></TFOOT></TABLE>",
            height: 120);

    [Fact]
    public void Table_valign_and_align() =>
        Check(
            nameof(Table_valign_and_align),
            "<TABLE BORDER=1 CELLPADDING=3 WIDTH=\"100%\"><TR><TD VALIGN=top>haut</TD><TD VALIGN=middle>milieu</TD><TD VALIGN=bottom>bas</TD>"
            + "<TD>ligne<BR>haute<BR>de trois</TD></TR>"
            + "<TR><TD ALIGN=left>gauche</TD><TD ALIGN=center>centre</TD><TD ALIGN=right>droite</TD><TD STYLE=\"vertical-align:bottom;text-align:right\">style</TD></TR></TABLE>",
            height: 130);

    [Fact]
    public void Table_nested() =>
        Check(
            nameof(Table_nested),
            "<TABLE BORDER=1 CELLPADDING=4 WIDTH=\"100%\"><TR><TD VALIGN=top>Extérieur</TD><TD>"
            + "<TABLE BORDER=1 CELLPADDING=2 WIDTH=\"100%\"><TR><TD>i1</TD><TD>i2</TD></TR><TR><TD COLSPAN=2>intérieur</TD></TR></TABLE></TD></TR></TABLE>",
            height: 120);

    [Fact]
    public void Table_cell_with_list_and_paragraphs() =>
        Check(
            nameof(Table_cell_with_list_and_paragraphs),
            "<TABLE BORDER=1 CELLPADDING=4 WIDTH=\"100%\"><COL WIDTH=\"35%\"><TR><TD VALIGN=top><B>Liste</B></TD><TD>"
            + "<P>Premier paragraphe.</P><P>Second <I>paragraphe</I>.</P><UL><LI>puce un<LI>puce deux</UL><DIV>un bloc</DIV><DIV>et un autre</DIV>fin</TD></TR>"
            + "<TR><TD><B>gras<TD>pas gras</TR></TABLE>",
            height: 220);

    [Fact]
    public void Table_missing_cells_and_widths() =>
        Check(
            nameof(Table_missing_cells_and_widths),
            "<TABLE BORDER=1 CELLPADDING=3 WIDTH=\"60%\" ALIGN=center><COL WIDTH=\"25%\"><TR><TD>un</TD><TD>deux</TD><TD>trois</TD></TR><TR><TD>seul</TD></TR></TABLE>",
            height: 90);
}
