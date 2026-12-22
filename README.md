# Coldwire.QuestPDF.Html

Bibliothèque .NET destinée à insérer du HTML dans des documents [QuestPDF](https://www.questpdf.com/).

> **État :** paliers A, A1, A2 et A3 implémentés (`p br strong em u ul ol li a span`) ; profil `LegacyIE` (paliers B1, B2 et B3) implémenté. Aucun package NuGet n'est publié.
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

## Profil pris en charge (paliers A, A1-A3 ; `LegacyIE` : voir plus bas)

Fragment HTML Unicode : `p`, `br`, `strong`, `em`, `u`, `ul`, `ol`, `li`, `a[href]`, `span[style]`. Les espaces sont collapsées comme en HTML, U+00A0 est conservé.
Toute autre balise est ignorée, son texte est conservé et un diagnostic `Warning` est produit ; les balises de bloc (`div`, `li`, `td`…) séparent les paragraphes.
Le HTML mal formé est récupéré comme par un navigateur (analyse HTML5).

- **Listes** (`ul`, `ol`, `li`) : une puce ou un numéro par item (`Row` : puce `AutoItem`, contenu `RelativeItem`), listes imbriquées indentées, `li > p` pris en charge, `ol start` respecté. Une liste placée directement dans une liste est rangée sous l'item précédent ; du texte étranger dans une liste est conservé hors de la liste.
- **Liens** (`a href`) : schémas `http`, `https`, `mailto` uniquement. Tout autre schéma (`javascript:`, `data:`, `file:`…), toute URL relative, protocole-relative ou contenant espaces, caractères de contrôle ou antislash est refusé : le texte est conservé sans lien et un diagnostic `LinkRejected` est produit. Les liens sont rendus en bleu souligné.
- **Couleur** (`span style="color:#RRGGBB"`) : seule la déclaration `color` au format `#RRGGBB` est interprétée (pas de cascade, pas de `<style>` ni de classes). Toute autre déclaration ou valeur (`red`, `#f00`, `rgb()`…) est ignorée avec un diagnostic `UnsupportedStyle`, le texte est conservé.

## Profil `LegacyIE` (paliers B1, B2 et B3)

```csharp
var model = HtmlDocumentModel.Parse(html, new HtmlParseOptions { Profile = HtmlProfile.LegacyIE });
```

`HtmlProfile.Strict` reste le défaut et garde exactement son comportement. `LegacyIE` ajoute, par une étape interne de normalisation entre l'analyse et le rendu, le HTML hérité d'Internet Explorer :

- **Alias (B1)** : `b i s strike del` (gras, italique, barré), `font face/color/size`, `div` et `center` (blocs sans marge propre, comme IE : deux `div` consécutifs ne sont pas espacés, deux `p` le sont), `h1`-`h6` (gras, tailles relatives à la taille de base), `blockquote` (retrait de 30 pt de chaque côté), `pre` (espaces et sauts de ligne conservés, tabulation = 4 espaces), `hr`, `sub`, `sup`. L'attribut `align` est lu sur `p`, `div` et les titres.
- **`style=""` (B3)**, sur tous ces éléments : `color`, `background-color` (et `background` réduit à une couleur), `font-size` (`px pt pc in cm mm em %` et mots-clés), `font-weight`, `font-style`, `text-decoration` (`underline`, `line-through`, `none`), `font-family`, `text-align`, et, sur les blocs seulement (`p div center h1-h6 blockquote pre`), `margin`, `padding` et `width` (longueur ou pourcentage ; `width` est la largeur du contenu, remplissages latéraux en plus, comme en CSS). Parseur de déclarations minimal : pas de cascade, pas de `<style>`, pas de classes ; la dernière déclaration valide l'emporte.
- **Couleurs** : `#rgb`, `#rrggbb`, noms CSS, `rgb()` (entiers ou pourcentages). `hsl()`, `rgba()`, `windowtext` et les autres mots-clés sont **ignorés avec un diagnostic** `UnsupportedStyle` (jamais devinés) ; le texte est conservé.
- **Polices** : `font face` et `font-family` ne sont utilisés que si la police est enregistrée auprès de QuestPDF (`FontManager`) ; sinon la police par défaut est conservée et un diagnostic est produit (QuestPDF refuse sinon de générer le document). Un bloc `pre` utilise une police à chasse fixe enregistrée (Consolas, Courier New…) si elle existe ; sinon un diagnostic `TextDegradation` (`pre-font`) est produit.
- **Limites** : valeurs bornées (marges et remplissages 300 pt, largeur 2 000 pt, taille de police 300 pt), retrait horizontal cumulé des boîtes imbriquées plafonné à 300 pt (`TextDegradation`, `box-inset`).
- **Tables (B2)** : `table tr td th caption col colgroup`, `thead tbody tfoot` (conteneurs transparents, ordre du document conservé), `colspan` et `rowspan`, et les attributs IE `border`, `cellpadding`, `bgcolor`, `width`, `align` (sur `table`), `align`, `valign`, `bgcolor` (sur `tr`, `td`, `th`), `width` (cellule et `col`). Rendu par `Table` de QuestPDF : chaque cellule est une colonne de blocs indépendante (paragraphes, listes, tables imbriquées), sans fusion de blocs ni fuite de style d'une cellule à l'autre. `th` est gras et centré, `valign` vaut `middle` par défaut comme dans IE, `border="N"` trace une bordure extérieure de N px et des filets intérieurs de 1 px (gris), `cellpadding` vaut 1 px par défaut. Dans une cellule, `style` lit `background-color`, `width`, `padding`, `text-align`, `vertical-align` et les propriétés de texte. Sans `width`, un tableau occupe toute la largeur disponible (IE l'ajustait au contenu) et les colonnes sans largeur se partagent le reste à parts égales (pas de largeur automatique selon le contenu).
- **Tables : cas tolérants et limites** : cellules manquantes (la grille reste continue), `colspan`/`rowspan` invalides (retour à 1, `UnsupportedAttribute`) ou démesurés (bornés à 64 colonnes et 1 000 lignes, `LimitExceeded`), recouvrement par un `rowspan` précédent (`colspan` réduit, `TextDegradation`), tables vides (rien), tables imbriquées jusqu'à 5 niveaux (au-delà : paragraphes, `TextDegradation` `table-depth`). `HtmlParseOptions.MaxTableCells` (10 000) borne le nombre de cellules : les cellules suivantes sont repliées dans la dernière (texte conservé, `LimitExceeded`) ; il en va de même au-delà de 64 colonnes ou 2 000 lignes. `tr`/`td` hors d'une `table` sont supprimés par l'analyse HTML5, leur texte est conservé mais sans séparation entre cellules. Non gérés (ignorés, `Info` ou `UnsupportedStyle`) : `cellspacing`, `height`, `nowrap`, bordures et marges en `style`, répétition de l'en-tête sur chaque page.

## Diagnostics

`HtmlDocumentModel.Diagnostics` : sévérité (`Info`, `Warning`, `Error`), code stable, construction, message, action et nombre d'occurrences (les diagnostics identiques sont regroupés). Par défaut, `Info` est masqué (`HtmlParseOptions.MinimumDiagnosticSeverity`).

## Sécurité et limites

Le HTML est traité comme non fiable : aucun accès réseau ni fichier, aucune image chargée, seuls les liens `http`, `https` et `mailto` sont rendus. `HtmlParseOptions` borne la taille d'entrée (`MaxInputLength`, 5 000 000), la profondeur (`MaxDepth`, 64), le nombre de nœuds et le nombre de diagnostics ; un dépassement tronque localement et produit un diagnostic `Error`.

## Licence QuestPDF

Cette bibliothèque est sous licence MIT (voir `LICENSE`) mais **ne configure jamais** `QuestPDF.Settings.License`. QuestPDF est sous double licence (Community, Professional, Enterprise) : c'est à l'application finale de choisir et de déclarer sa licence, après lecture du texte officiel (<https://www.questpdf.com/license>). Les tests de ce dépôt utilisent la licence Community, ce qui n'engage pas les consommateurs. Cette note n'est pas un avis juridique.

## Cibles et dépendances

`net8.0` et `net472`. Dépendances : QuestPDF (2026.9.2 ou plus récent) et AngleSharp (MIT, analyse HTML5, jamais exposé dans l'API publique).

## Développement

```bash
dotnet build --configuration Release
dotnet test --configuration Release --no-build
```

Les snapshots visuels sont des PNG comparés octet à octet (`tests/.../Snapshots`) ; `UPDATE_SNAPSHOTS=1` les régénère. Le corpus de HTML de style Internet Explorer (`tests/.../Corpus`) est entièrement inventé. Les tests de bout en bout utilisent le paquet NuGet `Coldwire.Rtf2Html`.

## Structure

- `src/Coldwire.QuestPDF.Html/` : bibliothèque.
- `tests/Coldwire.QuestPDF.Html.Tests/` : tests.
- `docs/superpowers/specs/` : spécifications (statut en tête de chaque document).
- `docs/third-party-notices.md` : dépendances et crédits.
