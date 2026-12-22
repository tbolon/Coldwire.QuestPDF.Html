# Coldwire.QuestPDF.Html

Bibliothèque .NET destinée à insérer du HTML dans des documents [QuestPDF](https://www.questpdf.com/).

> **État :** palier A implémenté (profil `p`, `br`, `strong`, `em`, `u`). Aucun package NuGet n'est publié.
> Spécification approuvée : [`docs/superpowers/specs/`](docs/superpowers/specs/2026-12-22-conception-initiale.md).

## Objectif

Rendre un fragment HTML dans un document QuestPDF, fidèle au texte visible et observable (diagnostics), sans moteur de navigation ni conversion HTML vers PDF.

Le projet est complémentaire de [Coldwire.Rtf2Html](https://github.com/tbolon/Coldwire.Rtf2Html) : celui-ci convertit du RTF en fragment HTML restreint, celui-là rend ce fragment dans QuestPDF.

## Exemple

```csharp
using Coldwire.QuestPDF.Html;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;

// À la charge de l'application : voir « Licence QuestPDF ».
QuestPDF.Settings.License = LicenseType.Community;

Document.Create(document => document.Page(page =>
{
    page.Margin(24);
    page.Content().Html("<p>Texte <strong>gras</strong> <em>italique</em> <u>souligné</u>.</p>");
})).GeneratePdf("exemple.pdf");
```

Avec la sortie de `Coldwire.Rtf2Html` et les diagnostics :

```csharp
var rtf = RtfConverter.ToHtml(richTextBox.Rtf);

var model = HtmlDocumentModel.Parse(rtf.Html);   // analyse réutilisable
foreach (var d in model.Diagnostics)
{
    Console.WriteLine($"{d.Severity} {d.Code} {d.Construction} x{d.Count} : {d.Message}");
}

container.Html(model, new HtmlRenderOptions { DefaultFontSize = 11 });
```

## Profil pris en charge (palier A)

Fragment HTML Unicode : `p`, `br`, `strong`, `em`, `u`. Les espaces sont collapsées comme en HTML, U+00A0 est conservé.
Toute autre balise est ignorée, son texte est conservé et un diagnostic `Warning` est produit ; les balises de bloc (`div`, `li`, `td`…) séparent les paragraphes.
Le HTML mal formé est récupéré comme par un navigateur (analyse HTML5).

## Diagnostics

`HtmlDocumentModel.Diagnostics` : sévérité (`Info`, `Warning`, `Error`), code stable, construction, message, action et nombre d'occurrences (les diagnostics identiques sont regroupés). Par défaut, `Info` est masqué (`HtmlParseOptions.MinimumDiagnosticSeverity`).

## Sécurité et limites

Le HTML est traité comme non fiable : aucun accès réseau ni fichier, aucune image chargée, aucun lien rendu (palier A). `HtmlParseOptions` borne la taille d'entrée (`MaxInputLength`, 5 000 000), la profondeur (`MaxDepth`, 64), le nombre de nœuds et le nombre de diagnostics ; un dépassement tronque localement et produit un diagnostic `Error`.

## Licence QuestPDF

Cette bibliothèque est sous licence MIT (voir `LICENSE`) mais **ne configure jamais** `QuestPDF.Settings.License`. QuestPDF est sous double licence (Community, Professional, Enterprise) : c'est à l'application finale de choisir et de déclarer sa licence, après lecture du texte officiel (<https://www.questpdf.com/license>). Les tests de ce dépôt utilisent la licence Community, ce qui n'engage pas les consommateurs. Cette note n'est pas un avis juridique.

## Cibles et dépendances

`net8.0` et `net472`. Dépendances : QuestPDF (2026.9.2 ou plus récent) et AngleSharp (MIT, analyse HTML5, jamais exposé dans l'API publique).

## Développement

```bash
dotnet build --configuration Release
dotnet test --configuration Release --no-build
```

Les snapshots visuels sont des PNG comparés octet à octet (`tests/.../Snapshots`) ; `UPDATE_SNAPSHOTS=1` les régénère. Les tests de bout en bout utilisent le paquet NuGet `Coldwire.Rtf2Html`.

## Structure

- `src/Coldwire.QuestPDF.Html/` : bibliothèque.
- `tests/Coldwire.QuestPDF.Html.Tests/` : tests.
- `docs/superpowers/specs/` : spécifications (statut en tête de chaque document).
- `docs/third-party-notices.md` : dépendances et crédits.
