# Spécification : Coldwire.QuestPDF.Html — conception initiale

- **Statut : Approuvé** (2026-12-22, choix du §14 retenus tels que proposés). Paliers A, A1, A2 et A3 implémentés ; B1, B2 et B3 implémentés (profil `LegacyIE`, §17 et §18) ; C reste à approuver individuellement.
- **Date :** 2026-12-22.
- **Portée :** objectifs, profil HTML, architecture, choix de la bibliothèque HTML, diagnostics, sécurité, tests, API, cibles, réutilisation et migration.
- **Sources :** audit de l'ancien projet (partie HTML, lecture seule), spike de comparaison (branche locale `spike/html-parser-comparison`, dossier `spike/`), métadonnées NuGet et dépôts officiels consultés le 2026-12-22.

## 1. Contexte

Ce projet reprend, en le reconstruisant, la partie HTML d'un ancien projet d'extensions QuestPDF. L'audit de cet ancien code relève :

- un parseur de type tokenizer (copie de BracketPipe, MIT) **sans arbre** et un renderer à un seul passage avec pile de styles globale ;
- des défauts reproduits : espace entre deux inlines perdue, styles qui fuient d'un bloc à l'autre, blocs fusionnés dans une cellule, listes imbriquées sans indentation, `li > p` sans puce ;
- l'absence de diagnostics, de validation des liens et de limites sur les images.

Les responsabilités sont séparées :

| Projet | Rôle |
|---|---|
| `Coldwire.Rtf2Html` (paquet public) | RTF vers fragment HTML restreint (`p`, `br`, `strong`, `em`, `u`, puis listes, liens, couleurs) + diagnostics. |
| `Coldwire.QuestPDF.Html` (ce projet) | Rendu d'un fragment HTML dans QuestPDF, y compris de l'ancien HTML d'Internet Explorer via un profil étendu ou un normaliseur. |

## 2. Objectifs et non-objectifs

### Objectifs

1. Rendre le HTML de `Coldwire.Rtf2Html` (profil A) sans perte de texte visible ni d'espaces, en conservant U+00A0.
2. Rendre une large part de l'ancien HTML IE (`font`, `span style`, `div`, tables, attributs `align`/`bgcolor`…) par paliers, avec dégradation observable.
3. Garantir structurellement l'absence de fuite de style (pile scopée liée à la récursion).
4. Exposer des diagnostics structurés alignés sur ceux de `Coldwire.Rtf2Html`.
5. Traiter tout HTML comme non fiable : pas d'E/S par défaut, schémas allowlistés, profondeur et taille bornées.
6. Cibles `net8.0` et `net472`, API publique minimale.

### Non-objectifs

- Un moteur de rendu HTML/CSS : pas de cascade CSS, de flottants, de positionnement, de JavaScript, de formulaires, de médias.
- Le support de `<style>`, des classes et des feuilles de style (hors palier explicitement approuvé plus tard).
- La conversion RTF (rôle de `Coldwire.Rtf2Html`).
- Fixer ou vendre la licence QuestPDF.
- Un contrat de fidélité pixel avec un navigateur ou avec l'ancien rendu.
- Publier sur NuGet (hors périmètre de cette spécification).

## 3. Profil HTML cible

### 3.1 Profil A (contrat de base)

Fragment HTML Unicode, sans `<html>`/`<body>`, balises `p`, `br`, `strong`, `em`, `u`. Caractères non ASCII littéraux, U+00A0 = espace insécable, entités `&amp; &lt; &gt;` (toutes les entités sont de toute façon décodées par le parseur).
Tout le reste : texte conservé, balise ignorée, diagnostic.

### 3.2 Paliers d'extension

| Palier | Contenu | Remarques |
|---|---|---|
| A | `p br strong em u` | Livraison initiale. |
| A1 | `ul ol li`, imbrication, `li > p` | Puce en `Row(AutoItem, RelativeItem)`. |
| A2 | `a[href]` (http, https, mailto) | Voir §8. |
| A3 | `span style="color:#RRGGBB"` | Parseur de déclarations minimal, pas de cascade. |
| B1 | Alias IE : `b i s strike del`, `font face/color/size`, `div`, `center`, `h1-h6`, `blockquote`, `pre`, `hr`, `sub sup` | Traduits par le normaliseur (§3.3). |
| B2 | Tables : `table tr td th`, `colspan rowspan`, `border cellpadding bgcolor valign align width`, `col`, `thead tbody tfoot` ignorés comme conteneurs | Table QuestPDF. |
| B3 | `style=""` étendu : `font-size` (px/pt/em/%/mots-clés), `font-weight`, `font-style`, `text-decoration`, `font-family`, `background-color`, `text-align`, `margin/padding` de bloc, `width` | Couleurs : `#rgb`, `#rrggbb`, noms, `rgb()` ; `hsl()`, `rgba()` et `windowtext` sont ignorés avec diagnostic (l'ancien code rendait `hsl(0,100%,50%)` en vert). |
| C | `dl dt dd`, images (opt-in), coupures de page (`ShowEntire`) | Selon besoin. |

### 3.3 Normaliseur IE : intégré mais séparé

**Recommandation :** une étape **interne** distincte « normalisation » entre le parseur et le rendu, activée par un profil (`HtmlProfile.Strict` = A/A1-A3 ; `HtmlProfile.LegacyIE` = B1-B3 en plus), plutôt qu'un paquet séparé dès le départ.

- La normalisation est une transformation arbre → arbre de nœuds neutres (`font` → couleur/taille ; `div` → bloc ; `b/i` → `strong/em` ; `div`/`p` vides → ligne vide ; `tbody` ignoré).
- Le renderer ne connaît que le modèle normalisé : il reste petit et testable.
- Rien n'empêche d'extraire la normalisation dans un paquet si un second consommateur apparaît (non retenu maintenant : la surface d'API et la maintenance doublent).

## 4. Architecture

```text
string html
  -> parse        (bibliothèque HTML, fragment, limites)
  -> conversion   (DOM -> modèle de nœuds interne, allowlist, profondeur bornée, diagnostics)
  -> normalisation (profil : IE -> A+, collapsing des espaces, lignes vides)
  -> arbre interne immuable (HtmlDocumentModel, réutilisable)
  -> rendu QuestPDF récursif (pile de styles scopée)
```

### 4.1 Modèle de nœuds interne

Types internes (non publics) : `Block` (paragraphe, titre, citation, liste, item, table, cellule, `hr`), `Inline` (texte, saut de ligne, run stylé, lien, image). Aucun type AngleSharp/HAP ne traverse la frontière de conversion : le DOM tiers est libéré dès la conversion, et la bibliothèque HTML reste remplaçable.

### 4.2 Rendu récursif et pile de styles

Patron inspiré de `QuestPDF.Markdown` (christiaanderidder, MIT, dépôt public, dernier commit constaté 2026-12-19) :

- analyse (arbre) séparée du rendu ; le composant de rendu parcourt récursivement blocs puis inlines ;
- bloc conteneur → `Column` (avec `Spacing`) ; item de liste → `Row(AutoItem puce + RelativeItem contenu)` ; tableau → `Table` ; feuille → `Text(...)` ;
- styles héritables : pile `Push`/`Pop` de `Func<TextStyle, TextStyle>` liée à la récursion, donc une fuite de style est impossible par construction (le `Pop` est dans un `try/finally` ou une portée `using`) ;
- options regroupées dans un objet d'options ; mode debug (zones colorées) comme possibilité ultérieure.

Il s'agit uniquement du **patron** : aucun code n'est copié sans vérification de licence et mention de crédit (§11). Markdig lui-même n'est pas utilisé (il refuse explicitement de devenir un convertisseur HTML).

### 4.3 Espaces

Le collapsing HTML (espace, tab, CR, LF) est fait sur l'arbre inline, **après** construction : un nœud blanc entre deux inlines est conservé comme une espace (corrige le défaut n° 1 de l'audit). U+00A0 n'est jamais collapsé. `<pre>` conserve les espaces.

### 4.4 Saut de ligne et lignes vides

`br` → saut de ligne dans le run ; `<p></p>` ne produit rien, `<p>&nbsp;</p>` produit une ligne vide ; `<div>x<br></div>` n'ajoute pas de ligne vide en fin de bloc (règle à figer par snapshot).

## 5. Choix de la bibliothèque HTML

### 5.1 Méthode

Spike jetable (`spike/HtmlSpike`, branche locale uniquement) : 17+2 cas d'entrée issus de l'audit, parsés par trois moteurs derrière une même interface, convertis vers un petit arbre de nœuds neutres ; mesures de temps et de mémoire sur 1, 100 et 5 000 paragraphes, build et exécution sous `net8.0` et `net472`. Contenu entièrement inventé. Résultats complets : `spike/cases-net8.md`, `spike/bench-*.md` (branche spike).

Les trois moteurs : **AngleSharp 1.11.3**, **HtmlAgilityPack 1.13.1**, **« maison »** (≈ 200 lignes : tokenizer + arbre, fermetures implicites `p/li/td/tr/dt/dd`, entités courantes, sans algorithme d'adoption des éléments de formatage). Le « maison » du spike est un plancher de vitesse, pas un candidat prêt pour la production.

### 5.2 Fiche des options (sources : NuGet.org et dépôts, 2026-12-22)

| Critère | AngleSharp | AngleSharp.Css | HtmlAgilityPack | Maison (type BracketPipe) | HtmlKit (non mesuré) |
|---|---|---|---|---|---|
| Version | 1.11.3 | 1.6.1 | 1.13.1 | — | 1.3.0 |
| Licence | MIT | MIT | MIT | MIT (BracketPipe, crédit requis) | MIT (NuGet) |
| Dernière publication | 2026-12-21 | 2026-12-21 | 2026-10-12 | BracketPipe : dernier push 2022-07-25 | 2026-11 (dépôt) |
| Cibles | net8.0, net10.0, net462, net472, netstandard2.0 | idem | net8.0, netstandard2.0, net35/40/45… (net472 → `Net45`) | net8.0 + net472 (à nous) | net8.0, net10.0, net462-48, netstandard2.0/2.1 |
| Dépendances transitives | net8.0 : aucune ; net472 : `System.Text.Encoding.CodePages` 8.0.0 (+ `System.Memory`, `Buffers`, `Unsafe`, `Numerics.Vectors`) | AngleSharp ≥ 1.11 ; `System.Memory` (net472) | aucune pour net8.0 / Net45 | aucune | net472 : `System.Buffers`, `System.Memory` |
| Taille DLL (net8.0) | 1,68 Mo | 1,37 Mo | 0,17 Mo | 0 (source interne) | 0,35 Mo |
| Modèle | DOM HTML5 conforme | + CSSOM, cascade | DOM tolérant, non HTML5 | tokenizer, arbre à écrire | tokenizer seul, pas d'arbre |
| Popularité (téléchargements NuGet) | ≈ 415 M | — | ≈ 403 M | — | — |

BracketPipe lui-même (nupkg 0.7.x) ne cible que `net35`, `net40`, `netstandard1.0` : d'où la copie interne de l'ancien projet.

### 5.3 Mesures (1 machine de développement, 24 cœurs, Release, médiane, un document = paragraphes riches avec gras, italique, souligné, `span style`, entités, `br`, lien)

**net8.0 (8.0.34)**

| Moteur | Paragraphes | Parse natif (ms) | Parse + arbre neutre (ms) | Alloué parse + arbre (Mo) | Retenu par le DOM natif (Mo) |
|---|---|---|---|---|---|
| AngleSharp | 1 | 0,020 | 0,022 | 0,02 | 0,01 |
| HtmlAgilityPack | 1 | 0,008 | 0,010 | 0,02 | 0,00 |
| Maison | 1 | 0,002 | 0,002 | 0,00 | — |
| AngleSharp | 100 | 0,78 | 0,99 | 0,67 | 0,32 |
| HtmlAgilityPack | 100 | 0,60 | 0,81 | 1,46 | 0,40 |
| Maison | 100 | 0,07 | 0,07 | 0,41 | 0,30 |
| AngleSharp | 5 000 | 22,3 | 31,5 | 32,4 | 15,9 |
| HtmlAgilityPack | 5 000 | 26,8 | 95,2 | 72,7 | 35,8 |
| Maison | 5 000 | 9,8 | 9,8 | 20,8 | 15,1 |

**net472 (CLR 4.0.30319.42000)**

| Moteur | Paragraphes | Parse natif (ms) | Parse + arbre neutre (ms) | Alloué parse + arbre (Mo) | Retenu par le DOM natif (Mo) |
|---|---|---|---|---|---|
| AngleSharp | 1 | 0,015 | 0,015 | 0,02 | 0,01 |
| HtmlAgilityPack | 1 | 0,006 | 0,007 | 0,02 | 0,01 |
| Maison | 1 | 0,002 | 0,002 | 0,01 | 0,00 |
| AngleSharp | 100 | 0,88 | 0,94 | 0,88 | 0,33 |
| HtmlAgilityPack | 100 | 0,52 | 0,62 | 1,65 | 0,80 |
| Maison | 100 | 0,14 | 0,14 | 0,52 | 0,33 |
| AngleSharp | 5 000 | 62,2 | 104,1 | 45,3 | 16,1 |
| HtmlAgilityPack | 5 000 | 77,4 | 125,8 | 82,1 | 39,7 |
| Maison | 5 000 | 21,4 | 21,2 | 25,5 | 16,7 |

Réserves : une seule machine, médiane de 3 000 / 300 / 40 itérations, bruit du GC visible sur les petites tailles, mesure d'allocation par `GC.GetAllocatedBytesForCurrentThread` (net8.0) et `AppDomain.MonitoringTotalAllocatedMemorySize` (net472). Pour mémoire, l'audit mesurait 320-430 ms pour **rendre** 5 000 paragraphes avec QuestPDF : le parse AngleSharp (≈ 32 ms net8.0, ≈ 104 ms net472) représente donc 8 à 25 % du total, sans impact perceptible sur des documents réels.

**Entrée hostile (profondeur) :** 10 000 puis 100 000 `<div>` imbriqués. AngleSharp plafonne la profondeur à **511** niveaux (aucun dépassement de pile, 18 ms puis 151 ms). HtmlAgilityPack et le « maison » parsent sans limite (100 000 niveaux), mais **tout consommateur récursif dépasse la pile** (le convertisseur du spike a levé un `Stack overflow` non rattrapable dès 10 000). Une limite de profondeur de notre côté est donc obligatoire quel que soit le moteur (§8).

### 5.4 Ce que chaque option corrige (cas du spike, résultats identiques sous net8.0 et net472)

| Cas | AngleSharp | HtmlAgilityPack | Maison |
|---|---|---|---|
| Espace entre inlines (`</strong> <em>`) | nœud « ␣ » conservé | idem | idem |
| Mal imbriqué `<b>a <i>b</b> c</i>` | reconstruit comme un navigateur : `c` reste en italique | `i` perdu pour `c` | idem HAP |
| `<b>` non fermé puis `<p>` | `b` rouvert dans chaque `p` suivant (comportement navigateur/IE) | `p` imbriqués **dans** `b` | idem HAP |
| `<span style>` non fermé fermé par `</p>` | borné au `p` | idem | idem |
| `<div>` dans `<td>` (IE, majuscules) | conservés, noms en minuscules, `tbody` **ajouté** | conservés, pas de `tbody` | idem HAP |
| Listes imbriquées, `li` non fermé, `li > p` | correct | correct | correct |
| Attributs sans guillemets, casse mixte | correct | correct | correct |
| Attribut dupliqué | premier conservé (règle HTML5) | doublon conservé | doublon conservé |
| Entités : `&eacute; &#233; &#x20AC;` | décodées | **à décoder soi-même** (`HtmlEntity.DeEntitize`) | table partielle |
| `&#99999999;` | U+FFFD | laissé tel quel | U+FFFD |
| `&unknown;` | laissé tel quel | idem | idem |
| U+00A0 littéral et `&nbsp;` | préservé | préservé | préservé |
| `p` non fermés + `div` | corrects | corrects | corrects |
| Bloc dans inline (`<b>a<p>b</p>c</b>`) | conservé tel quel (le renderer doit gérer) | idem | idem |
| `dl/dt/dd`, `table` sans fermetures, `th` | corrects | corrects | corrects |
| `script`, `style`, commentaires | `script`/`style` conservés comme éléments (à ignorer), commentaires retirés | idem | idem |
| Profondeur illimitée | plafonnée à 511 | **non plafonnée** | **non plafonnée** |

Constats importants :

1. **Le défaut « espace perdue » de l'ancien code ne venait pas du parseur** : les trois moteurs conservent le nœud blanc. Il disparaissait dans `HandleText` du renderer. Tout arbre l'élimine si le renderer ne le jette pas.
2. **Les « fuites de style » de l'audit sont de deux natures.** (a) Un défaut de pile globale, éliminé par la récursion sur un arbre. (b) Une **fidélité de navigateur** : `<b>` jamais fermé met bien en gras tout ce qui suit dans le conteneur. AngleSharp, HAP et le maison reproduisent ce comportement, sous deux formes différentes d'arbre (réouverture dans chaque `p` vs imbrication). Avec une pile scopée, la portée est bornée au conteneur parent, sans fuite hors de la cellule ou du fragment.
3. **Seul AngleSharp applique les règles de récupération HTML5** (réouverture des éléments de formatage, plafond de profondeur, table d'entités complète, règle des attributs dupliqués). Les autres options nécessitent de réimplémenter ces règles, et le résultat diverge du comportement des navigateurs (donc d'Internet Explorer pour ce qui est de la récupération d'erreurs).
4. **Les trois moteurs laissent des blocs dans des inlines** : le convertisseur vers le modèle interne doit les traiter (fermer le run, ouvrir un bloc).
5. **`tbody` implicite** avec AngleSharp : le convertisseur l'aplatit.

### 5.5 Recommandation

**AngleSharp (cœur uniquement), sans AngleSharp.Css, derrière une frontière interne.**

Arguments :

- seule option qui donne un arbre identique à celui d'un navigateur sur le HTML mal formé (imbrication, entités, attributs, tableaux), ce qui est le problème central des anciens HTML IE ; le coût de ces règles n'est pas à notre charge ;
- licence MIT, release du jour (2026-12-21), cibles `net8.0` et `net472` natives, une seule dépendance transitive propre à net472 (`System.Text.Encoding.CodePages`, déjà fournie par la chaîne QuestPDF/`netstandard2.0` ou ajoutée par NuGet) ;
- plafond de profondeur natif, qui réduit un risque de sécurité ;
- coût de performance faible en valeur absolue : ≈ 1 ms pour 100 paragraphes, ≈ 32 ms pour 5 000 (net8.0), contre plusieurs centaines de ms pour le rendu QuestPDF ;
- ≈ 3 fois plus lent et 1,5 fois plus gourmand qu'un tokenizer minimal, mais 3 fois plus rapide et moitié moins gourmand que HAP sur 5 000 paragraphes (net8.0) ;
- coût principal : 1,7 Mo de DLL en plus (sans trimming). Acceptable pour une bibliothèque de rendu PDF (QuestPDF pèse déjà 50 Mo dans le nupkg).

Pourquoi pas les autres :

- **HtmlAgilityPack** : plus léger (170 Ko) et sans dépendance, mais pas conforme HTML5 (pas de réouverture des éléments de formatage, `p` imbriqués dans `b`), entités à décoder manuellement, pas de plafond de profondeur, allocation × 2,2 et durée × 3 sur 5 000 paragraphes. À retenir si la taille du binaire devenait un critère bloquant.
- **Maison** : le plus rapide (≈ 10 ms pour 5 000 paragraphes), mais la maintenance de l'arbre, des entités (2 231 noms HTML5) et de la récupération d'erreurs est précisément le coût que le propriétaire veut éviter ; ne résout pas la réouverture des formatages, ni la profondeur sans code additionnel.
- **AngleSharp.Css** : 1,4 Mo supplémentaires et une cascade complète dont le projet n'a pas besoin tant que `<style>` et les classes sont des non-objectifs. Les déclarations `style=""` seront lues par un petit parseur interne (couleurs, longueurs). À réévaluer uniquement si un palier « feuilles de style » est approuvé.
- **HtmlKit** (tokenizer seul, MIT d'après NuGet, release récente) : équivalent d'un maison maintenu ; **non mesuré** dans le spike.

Mitigations : (1) la conversion DOM → modèle interne est la seule frontière (aucun type AngleSharp en API publique) ; (2) AngleSharp est configuré sans chargement externe (aucun `IConfiguration` avec loaders, pas de scripting) ; (3) options `HtmlParserOptions` : pas de scripting, positions de source activées si le coût est acceptable (à vérifier) pour alimenter les diagnostics ; (4) la bibliothèque HTML peut être remplacée sans changer l'API publique.

## 6. Diagnostics

Alignés sur `Coldwire.Rtf2Html` (sévérité, code stable, message, action appliquée, construction concernée, position lorsque disponible), avec un niveau supplémentaire :

```csharp
public enum HtmlDiagnosticSeverity { Info, Warning, Error }

public enum HtmlDiagnosticCode
{
    UnsupportedElement,     // balise ignorée, texte conservé
    UnsupportedAttribute,
    UnsupportedStyle,       // propriété CSS ou valeur ignorée (ex. rgba(), %)
    InvalidMarkup,          // récupération HTML5 (imbrication, balise non fermée)
    LinkRejected,           // schéma non autorisé
    ImageSkipped,           // image non chargée (réseau désactivé, src relatif, taille)
    ImageFailed,
    LimitExceeded,          // profondeur, taille, nombre de nœuds
    TextDegradation,
}
```

- **Info** : normalisation sans perte (ex. `font` converti, `tbody` ignoré) ; désactivée par défaut.
- **Warning** : perte locale récupérable (balise ou style ignoré).
- **Error** : dégradation plus grave (image échouée, limite dépassée, fragment tronqué).
- **Regroupement** : les diagnostics identiques (même code + même construction) sont fusionnés avec un compteur et la première position, pour qu'un document de 5 000 paragraphes ne produise pas 5 000 lignes. Un plafond de nombre de diagnostics est appliqué (`LimitExceeded` en dernier).
- Ordre stable (ordre du document), codes indépendants des exceptions.
- Coordination : `Coldwire.Rtf2Html` expose aujourd'hui `Warning` et `Error` uniquement ; l'ajout de `Info` y est à discuter, sinon `Info` reste propre à ce projet. Les noms exacts des types sont à aligner avant publication (types distincts, non partagés, pour éviter une dépendance entre paquets).
- Canal : résultat de préparation (`HtmlDocumentModel.Diagnostics`) et/ou rappel `Action<HtmlDiagnostic>` dans les options. Le rendu ne lève pas d'exception sur du contenu dégradé ; une exception n'est levée que pour un `null` ou une limite dure configurée comme fatale.

## 7. API publique minimale

```csharp
namespace Coldwire.QuestPDF.Html;

public static class HtmlContainerExtensions
{
    // Cas simple : rend le fragment dans le conteneur.
    public static void Html(this IContainer container, string html, HtmlRenderOptions? options = null);
}

public sealed class HtmlDocumentModel   // analyse séparée, réutilisable, thread-safe en lecture
{
    public static HtmlDocumentModel Parse(string html, HtmlParseOptions? options = null);
    public IReadOnlyList<HtmlDiagnostic> Diagnostics { get; }
}

public sealed class HtmlParseOptions { /* Profile, MaxInputLength, MaxDepth, MaxNodes, DiagnosticLevel, OnDiagnostic */ }
public sealed class HtmlRenderOptions { /* DefaultFontFamily, DefaultFontSize, Spacing, LinkPolicy, ImageLoader, ... */ }
public enum HtmlProfile { Strict, LegacyIE }
public sealed record HtmlDiagnostic(...);
```

Principes : aucune exposition de type tiers (AngleSharp) ni du modèle interne ; chargement d'images par un délégué fourni par l'application (§8) ; surcharge `Html(this IContainer, HtmlDocumentModel, HtmlRenderOptions?)` pour réutiliser l'analyse. Le nom de la méthode d'extension (`Html` vs `HTML` de l'ancien code) est à confirmer.

## 8. Sécurité et limites

Tout HTML est non fiable.

- **Liens :** schémas autorisés par défaut `http`, `https`, `mailto` ; références protocole-relatives, backslashes, espaces, caractères de contrôle, `javascript:`, `data:`, `file:` refusés (texte rendu sans lien, diagnostic `LinkRejected`). Même règle que le writer de `Coldwire.Rtf2Html`. Personnalisable par une liste de schémas.
- **Images :** aucun chargement par défaut. Un `ImageLoader` explicite est fourni par l'application (opt-in) ; `data:` base64 autorisé seulement s'il est activé, avec taille maximale ; réseau jamais utilisé implicitement (pas de SSRF par défaut) ; timeout, taille max et nombre max d'images lorsque l'application fournit un chargeur HTTP de référence (palier C). Pas de `GetAwaiter().GetResult()` caché. Image non chargée : texte `alt` si présent + diagnostic `ImageSkipped`.
- **Limites :** `MaxInputLength` (par défaut 5 Mo de caractères), `MaxDepth` (par défaut 64 — le plafond natif 511 d'AngleSharp ne suffit pas pour un rendu récursif QuestPDF), `MaxNodes`, `MaxTableCells`, `MaxDiagnostics`. Dépassement : troncature locale + `Error` `LimitExceeded`.
- **AngleSharp :** aucun chargeur de ressources, scripting désactivé, pas de `IBrowsingContext` avec réseau.
- **Rendu :** la récursion du renderer est bornée par `MaxDepth` (le spike a montré qu'un consommateur récursif plante en `StackOverflow`, non rattrapable, dès 10 000 niveaux).
- **Polices :** la police demandée par `font face` n'est utilisée que si elle est enregistrée ; sinon la police par défaut est conservée, sans I/O.

## 9. Tests

- **Unitaires** : parse/normalisation (arbre attendu en texte), profils, CSS, entités, espaces (U+00A0), diagnostics, limites, liens.
- **Snapshots visuels** : xUnit v3 + Verify (comme l'ancien projet), JPEG 144 dpi, tolérance à fixer (1,5 % ancien). Chaque snapshot associé à un cas d'entrée nommé et lisible.
- **Corpus de régression des cas du spike** : les 19 cas deviennent des tests d'arbre (indépendants du rendu).
- **Corpus d'anciens HTML IE** : constitué à partir d'échantillons **anonymisés et réécrits avec du contenu inventé**, conservant uniquement la structure (balises, imbrication, attributs). Aucun texte métier, aucun nom, aucune donnée. Revue manuelle avant commit.
- **Propriétés** : aucune exception sur entrées arbitraires (fuzz léger : HTML tronqué, profondeur, octets aléatoires).
- **Doubles cibles** : exécution sur `net8.0` et `net472` en CI locale (sous Windows).
- **Performances** : bench indicatif (1, 100, 5 000 paragraphes), non bloquant.
- **Runner :** Microsoft.Testing.Platform, comme `Coldwire.Rtf2Html`.

## 10. Cibles, dépendances, licence QuestPDF

- **Cibles :** `net8.0;net472`, `LangVersion 12`, nullable, `TreatWarningsAsErrors`, `PolySharp` privé pour net472 si besoin.
- **QuestPDF :** la version courante sur NuGet est **2026.9.2** (cibles `net8.0`, `net10.0`, `netstandard2.0` — donc compatible `net472` via `netstandard2.0`). L'ancien projet utilise 2026.2.2. **Proposition :** compiler et tester contre 2026.9.2 ; plancher de dépendance = 2026.9.2 (à abaisser seulement si un consommateur le demande et que les tests passent).
- **Dépendances de la bibliothèque :** QuestPDF et AngleSharp uniquement.
- **Licence QuestPDF (note à reproduire dans le README) :** QuestPDF est sous double licence (Community / Professional / Enterprise) ; son fichier `LICENSE.md` (version 3.0, effective le 2026-07-06) indique une licence Community gratuite pour certains usages (personnel, apprentissage, certaines organisations sous un seuil de chiffre d'affaires annuel de 1 000 000 USD, entre autres) et exclut notamment les entités publiques et sociétés cotées ; les autres usages de production exigent une licence payante. **La bibliothèque ne configure jamais `QuestPDF.Settings.License`** : l'application finale doit choisir et déclarer sa licence, et lire le texte officiel (https://www.questpdf.com/license). Les tests de ce dépôt utilisent la licence Community, ce qui n'engage pas les consommateurs. Ce résumé n'est pas un avis juridique et doit être revalidé.
- **Paquet NuGet :** PackageLicenseExpression MIT ; notice de tiers (AngleSharp MIT, etc.) ; aucune publication dans le cadre de cette spécification.

## 11. Réutilisation de l'ancien projet

| Élément | Décision proposée | Condition |
|---|---|---|
| Parseur BracketPipe interne (`HtmlParsing/`) | **Non repris** (remplacé par AngleSharp) | — |
| `HtmlRenderer` (machine à états) | **Non repris** (réécriture récursive) | — |
| `CssStyleParser` (couleurs, tailles) | Reprise partielle possible, réécrite si défauts (`hsl()`) | Vérifier propriété du code et licence ; conserver l'historique de copyright |
| Tests unitaires (`CssStyleParserTests`…) | Reprise après relecture | Aucun contenu métier |
| Snapshots JPEG (≈ 211 fichiers `verified`) | **Pas de reprise en bloc** | Les noms (`HtmlNote…`) et possiblement les textes suggèrent un contexte métier ; le dépôt est public. Les cas utiles sont **recréés** avec du contenu inventé et régénérés |
| Schéma des cas `tc_*` (idées de cas) | Reprise des *idées* de cas, pas des fichiers | — |
| README/docs | Réécrits | — |

Crédits et licences :

- L'ancien projet est de Thomas Bolon et publié sous MIT d'après l'audit ; **à confirmer avant reprise de tout fichier** : aucune reprise tant que les droits (auteur, éventuel employeur) ne sont pas confirmés par le propriétaire.
- BracketPipe (erdomke, MIT) : sans objet si rien n'est repris ; sinon `LICENSE-BracketPipe.txt` et mention dans `docs/third-party-notices.md`.
- QuestPDF.Markdown (christiaanderidder, MIT) : on s'en inspire pour le **patron** d'architecture (arbre + récursion + pile de styles) ; toute reprise de code exige la mention de la licence et du copyright d'origine. L'historique de décision est consigné dans `docs/third-party-notices.md` (à créer à l'implémentation).
- Historique git : **ne pas importer** l'historique de l'ancien dépôt (contient des références de tickets métier) ; le nouveau dépôt part d'un historique propre.

## 12. Plan de migration (ancien projet vers nouveau)

1. **Approuver cette spécification** (et les décisions de §14).
2. **Palier A** : modèle de nœuds, conversion AngleSharp, rendu récursif de `p br strong em u`, diagnostics, limites ; tests d'arbre (19 cas) et snapshots inventés. Cible : consommer directement la sortie de `Coldwire.Rtf2Html`.
3. **A1-A3** (listes, liens, couleurs) avec tests de non-régression des défauts de l'audit.
4. **Profil `LegacyIE`** (B1-B3) et corpus anonymisé d'anciens HTML.
5. **Comparaison de rendu** ancien/nouveau sur le corpus anonymisé (hors dépôt si nécessaire) ; écarts documentés (espaces, fuites, listes : corrections attendues).
6. **Côté applications** : remplacer `container.HTML(...)` par `container.Html(...)`, définir `QuestPDF.Settings.License`, brancher les diagnostics, configurer le chargeur d'images (opt-in).
7. **Retrait de l'ancien paquet** après validation ; l'ancien dépôt reste en lecture seule.
Aucune publication NuGet n'est décidée ici.

## 13. Risques

- **Divergence navigateur vs fidélité IE** : AngleSharp suit HTML5, pas les bizarreries d'IE (modèle de boîte, `<font>` imbriqués). Mitigation : corpus et normaliseur.
- **Taille de dépendance** (1,7 Mo) et chaîne transitive sur net472 (`System.Memory`…). Mitigation : frontière interne, repli HAP possible.
- **Bloc dans inline** : le modèle interne doit découper un run pour ouvrir un bloc ; comportement à figer par snapshot.
- **Performances sur net472** : parse AngleSharp 5 000 paragraphes ≈ 104 ms ; acceptable, à surveiller.
- **Dérive de QuestPDF** (API, licence) : version plancher + tests de rendu.
- **Données métier** dans un corpus : revue systématique avant commit (dépôt public).

## 14. Décisions à approuver

1. **Bibliothèque HTML : AngleSharp (cœur), sans AngleSharp.Css, frontière interne** (alternative de repli : HtmlAgilityPack).
2. **Normaliseur IE intégré** comme étape interne par profil (`Strict` / `LegacyIE`), pas de paquet séparé au départ.
3. **Paliers** A → A1/A2/A3 → B1/B2/B3 → C ; `<style>` et classes en non-objectif.
4. **Cibles et versions** : `net8.0;net472`, QuestPDF plancher 2026.9.2.
5. **Diagnostics** : `Info/Warning/Error`, regroupement, plafond ; discussion d'un `Info` côté `Coldwire.Rtf2Html`.
6. **Sécurité** : schémas `http/https/mailto`, images opt-in sans réseau par défaut, `MaxDepth` 64, `MaxInputLength` 5 Mo.
7. **Réutilisation** : aucune reprise de snapshots en bloc ; reprise de code seulement après confirmation des droits ; pas d'import d'historique.
8. **Nom de l'API** (`Html` vs `HTML`) et espace de noms `Coldwire.QuestPDF.Html`.

## 15. Mise en œuvre du palier A : écarts à la spécification

Implémenté sur la branche `feat/palier-a`. Écarts et précisions :

- `HtmlProfile` ne contient que `Strict` ; `LegacyIE` arrive avec B1.
- Les diagnostics n'ont pas encore de position source ; `Construction` est une chaîne (nom de balise ou de limite) et `Count` donne le nombre d'occurrences regroupées. Les codes implémentés : `UnsupportedElement`, `UnsupportedAttribute` (Info, masqué par défaut), `OmittedContent`, `ImageSkipped`, `LimitExceeded`. `LinkRejected`, `ImageFailed`, `InvalidMarkup` et `TextDegradation` ne sont pas utilisés à ce palier.
- `HtmlParseOptions` : ajout de `MinimumDiagnosticSeverity` (défaut `Warning`) et de `OnDiagnostic` (appelé une fois par diagnostic regroupé, en fin d'analyse) ; `MaxNodes` vaut 500 000 par défaut.
- `HtmlRenderOptions` : `DefaultFontFamily`, `DefaultFontSize`, `ParagraphSpacing`, `ParseOptions` (utilisé par `Html(string)`). `LinkPolicy` et `ImageLoader` arrivent avec A2 et C.
- Les balises de bloc non supportées (`div`, `li`, `td`, titres…) séparent les paragraphes ; les autres balises non supportées sont transparentes. `img` est remplacé par son texte `alt`.
- Un `<strong>` jamais fermé reste actif dans les paragraphes suivants du **même fragment** (récupération HTML5), mais jamais au-delà ; chaque appel `Html()` est indépendant.
- Un `<br>` final n'ajoute pas de ligne ; un paragraphe réduit à `<br>` donne une ligne vide.
- Les snapshots sont des PNG 96 dpi comparés octet à octet (identiques sous net8.0 et net472 sur la machine de développement), et non des JPEG avec tolérance ; à reconsidérer si la CI change de machine.

## 16. Mise en œuvre des paliers A1, A2 et A3 : écarts à la spécification

Implémenté sur la branche `feat/palier-a1` (go du propriétaire pour A1, A2 et A3). Écarts et précisions :

- **Modèle :** les blocs sont désormais `ParagraphNode` et `ListNode` (items = listes de blocs) ; les inlines enveloppants (`StyleNode`, `ColorNode`, `LinkNode`) partagent une base interne. Rien de tout cela n'est public.
- **Listes (A1) :** puce `•` pour tous les niveaux, numéro `n.` aligné à droite pour `ol` ; `start` est lu, `type`, `value` et `reversed` sont ignorés (Info `UnsupportedAttribute`). Un `li` hors liste reste un bloc non supporté (`UnsupportedElement`, texte conservé). Une liste directement dans une liste (HTML hérité) est rangée sous l'item précédent ; du texte ou une autre balise étrangère coupe la liste, qui reprend la numérotation ensuite. Un item vide garde sa puce. Nouvelle option `HtmlRenderOptions.ListItemSpacing` (défaut 2 pt), non prévue au §7.
- **Liens (A2) :** la politique est fixe (`http`, `https`, `mailto`) ; `HtmlRenderOptions.LinkPolicy` et une liste de schémas personnalisable (§8) ne sont **pas** implémentés. Si elle est ajoutée, elle sera dans `HtmlParseOptions` puisque la décision est prise à l'analyse. Les blancs de début et de fin sont retirés (comme un navigateur) ; tout caractère de contrôle, blanc ou antislash à l'intérieur, toute URL relative ou protocole-relative (`//`), toute URL absolue invalide est refusé. Diagnostic `LinkRejected` (Warning) dont la construction est le schéma refusé ou `(relative)`, `(invalid)`, `(empty)`, `(missing)` (une ancre sans `href` est donc signalée). Seul `href` est interprété sur `a` ; les autres attributs sont Info. Les liens sont rendus en `#0563C1` souligné, avant toute couleur interne.
- **Couleur (A3) :** nouveau code `UnsupportedStyle` (ajouté en fin d'énumération avec `LinkRejected`, pour garder stables les valeurs existantes). Le parseur de déclarations découpe sur `;`, lit `color` au format `#RRGGBB` (casse libre, normalisé en majuscules) ; `!important`, `#rgb`, noms, `rgb()` et toute autre propriété sont ignorés avec diagnostic (construction = nom de propriété, tronqué à 40 caractères). La dernière déclaration valide l'emporte ; une déclaration invalide n'annule pas la précédente. `style` n'est interprété que sur `span` ; ailleurs il reste un attribut Info.
- **Éléments non supportés :** `span` n'est plus signalé ; `span` sans couleur valide est transparent.
- **Snapshots :** le snapshot `Unsupported_markup_keeps_text` a été modifié (il utilisait `span` et `ul`, désormais supportés ; il utilise maintenant `font` et `dl`).
- **Revue de la PR (précisions) :** `ol start` accepte tout entier 32 bits signé (numérotation en 64 bits, sans dépassement) ; une valeur refusée donne un `Warning` `UnsupportedAttribute` de construction `ol[start]`. La colonne de puces est commune à toute la liste. Le retrait est plafonné à 8 niveaux de listes imbriquées (`TextDegradation`, construction `list-indent`) : au-delà, les items sont rendus sans puce ni retrait supplémentaire, texte conservé, pour éviter un échec de mise en page QuestPDF sur une largeur épuisée ; le plafond ne dépend pas de la largeur réelle du conteneur, un conteneur très étroit peut donc encore échouer. Le texte inline contigu hors `li` dans une liste forme un seul paragraphe. Les commentaires et les blancs HTML isolés entre items sont sans effet ; U+00A0, U+2003 et autres espaces non HTML sont conservés. Tout espace Unicode, contrôle ou caractère de format dans un `href` est refusé.

## 17. Mise en œuvre des paliers B1 et B3 (profil `LegacyIE`) : écarts à la spécification

Implémenté sur la branche `feat/palier-b1` (go du propriétaire pour le palier B, découpé en deux PR : B1 + B3 ici, B2 tables ensuite). Écarts et précisions :

- **Profil :** `HtmlProfile.LegacyIE` ajouté ; `Strict` reste le défaut et son comportement (arbres, diagnostics, snapshots) est inchangé.
- **Normaliseur :** classes internes `LegacyNormalizer` (alias et attributs hérités vers une forme canonique), `StyleInterpreter` (déclarations `style`), `CssColor` et `FontCatalog`. Au lieu d'une passe arbre vers arbre séparée (§3.3), la traduction se fait **élément par élément pendant la conversion** : le DOM tiers ne doit pas sortir du convertisseur, et un arbre neutre intermédiaire aurait doublé le modèle pour un gain nul à ce stade. Le renderer ne connaît toujours que le modèle normalisé. À reconsidérer si B2 le justifie.
- **Modèle :** `FormatNode` (format de texte : gras, italique, souligné, barré, couleur, fond, taille, police, exposant/indice, chaque propriété pouvant être « inchangée » ou forcée, d'où `font-weight:normal` qui annule un `b` parent), `BoxNode` (marges, remplissage, fond, largeur), `RuleNode` (`hr`) ; `ParagraphNode` gagne `Align` et `Preserve`, `BlockNode` gagne `Tight`. Rien n'est public.
- **Pas de diagnostic Info pour les alias :** la traduction d'un alias (`font`, `b`, `center`…) est une normalisation sans perte ; elle n'émet rien (le §6 la rangeait en Info, désactivé par défaut). Les attributs non lus restent signalés en Info.
- **`div` et `center` (blocs « serrés ») :** comme dans IE, deux blocs issus de `div`/`center` consécutifs ne sont pas séparés par `ParagraphSpacing`, tout autre voisinage (`p`, titre, citation, liste) l'est. `div` sans propriété de boîte est aplati (pas de `BoxNode`). Une boîte issue d'un `div`/`center` reste « serrée » même avec fond, marge ou remplissage vertical : la séparation vient de la boîte elle-même. Les contenus d'un `div` héritent de sa couleur, taille, alignement… par la pile des inlines actifs, déjà utilisée pour `strong`.
- **Titres :** gras, tailles `2em`, `1,5em`, `1,17em`, `1em`, `0,83em`, `0,67em` relatives à la taille héritée (corrige le défaut d'audit de titres à taille absolue). `blockquote` : marges latérales de 30 pt. `pre` : espaces conservés, tabulation = 4 espaces, un saut de ligne final retiré, police à chasse fixe enregistrée (Consolas, Courier New, Courier, Lucida Console, DejaVu Sans Mono, Liberation Mono, Menlo, Monaco) sinon police par défaut et `TextDegradation` `pre-font`. `hr` : filet gris de 1 pt ; ses attributs (`width`, `size`, `noshade`) sont ignorés (Info).
- **Attribut `align`** lu sur `p`, `div` et `h1`-`h6` (valeurs `left right center justify`, sinon `UnsupportedAttribute` `align`). Le §3.2 le rattache à B2 (tables) ; il est livré ici car il est omniprésent dans le HTML IE hors tables.
- **Tailles :** `font size` 1 à 7 et `+n`/`-n` (bornés à 1..7) valent 0,625 ; 0,8125 ; 1 ; 1,125 ; 1,5 ; 2 ; 3 fois la taille de base. Mots-clés CSS (`xx-small`…`xxx-large`) relatifs à la taille de base ; `smaller`/`larger` à la taille héritée ; `em` et `%` relatifs à la taille héritée ; `px` = 0,75 pt. La taille de base est `HtmlRenderOptions.DefaultFontSize`, sinon 12 pt (défaut de QuestPDF). Une taille sans unité (autre que dans un mot-clé), nulle ou négative est refusée. Résultat borné à 1-300 pt au rendu.
- **Unités :** en plus de `px pt em %`, `pc in cm mm` sont acceptés (le HTML exporté par Word en contient). `em` des marges, remplissages et largeurs est relatif à la taille de base (pas à la taille propre de l'élément).
- **Propriétés `style` lues :** `color`, `background-color`, `background` (une couleur seule), `font-size`, `font-weight` (`normal bold bolder lighter 100`-`900`), `font-style` (`normal italic oblique`), `text-decoration` (`underline`, `line-through`, `none` ; `none` retire aussi le soulignement d'un lien, contrairement à CSS strict), `font-family`, `text-align` (`left right center justify start`), `margin*`, `padding*`, `width`. `!important` est retiré sans effet de priorité ; les commentaires `/* */` sont ignorés ; le découpage respecte guillemets et parenthèses. Toute autre propriété, valeur invalide ou propriété de boîte sur un élément qui n'en a pas (inline, `ul`, `ol`, `li`) est ignorée avec `UnsupportedStyle` (texte conservé). `style` est lu sur tous les éléments supportés ; sur un élément non supporté, il reste un attribut ignoré.
- **Diagnostics de style :** code `UnsupportedStyle`, construction `propriété` pour une propriété ou valeur non supportée (`font-size`, `margin`…) ou `propriété:cause` pour une couleur refusée (`color:hsl()`, `color:rgba()`, `color:windowtext`, `color:keyword` pour `transparent`/`inherit`/`currentcolor`, `color:invalid`) ; `propriété:out-of-range` quand une valeur trop grande est ramenée au maximum (marges et remplissages 300 pt, largeur 2 000 pt, taille 300 pt). `hsl()` n'est plus jamais rendu en vert : refusé, couleur héritée conservée. `font face` non enregistrée : `UnsupportedStyle` `font-family` ; `font size` invalide : `UnsupportedAttribute` `font[size]`.
- **Couleurs :** `#rgb`, `#rrggbb`, 147 noms CSS plus `rebeccapurple`, `rgb(r,g,b)` en entiers ou pourcentages (valeurs bornées à 0-255). Dans `font color`, `RRGGBB` sans dièse est aussi lu (HTML hérité).
- **Polices (§8) :** la famille demandée (`font face`, `font-family`) n'est retenue que si elle figure dans `FontManager.GetRegisteredFonts()` (comparaison insensible à la casse), vérifiée à l'analyse puis de nouveau au rendu ; sinon la police par défaut est conservée avec diagnostic. QuestPDF 2026.9 lève en effet une exception pour une police absente. Aucune E/S ; la liste des polices est celle de QuestPDF.
- **Plafond de retrait :** le retrait horizontal cumulé des boîtes imbriquées (marges et remplissages latéraux, `em` compté sur 12 pt) est plafonné à 300 pt ; au-delà, les marges et remplissages latéraux des boîtes suivantes sont retirés (`TextDegradation` `box-inset`), texte conservé, comme pour les listes (§16). Un conteneur très étroit peut encore échouer à la mise en page.
- **Largeur :** `width` désigne la largeur du contenu, comme en CSS (`content-box`) : la boîte occupe au plus `width` plus les remplissages latéraux (`width:100pt` avec 10 pt de remplissage de chaque côté occupe 120 pt, contenu de 100 pt) ; en pourcentage (jusqu'à 100 %), la boîte occupe cette part de la largeur disponible ; les marges `auto` ne sont pas gérées (diagnostic).
- **Non couverts ici :** tables et leurs attributs (B2), `<style>` et classes, `line-height`, `text-transform`, `vertical-align`, bordures, hauteurs, `font` raccourci, `float` et positionnement : ignorés avec diagnostic.
- **Tests :** arbres et diagnostics (`LegacyAliasTests`, `LegacyStyleTests`, `CssColorTests`), corpus de six documents de style IE/MSHTML au contenu inventé (`tests/.../Corpus`, ressources embarquées : texte visible comparé à celui d'AngleSharp dans les deux profils, diagnostics attendus, rendu PDF) et 22 snapshots PNG `Legacy_*` à valider visuellement. Les snapshots existants sont inchangés.

## 18. Mise en œuvre du palier B2 (tables, profil `LegacyIE`) : écarts à la spécification

Implémenté sur la branche `feat/palier-b2` (go du propriétaire pour B2). Les tables ne sont lues que par `LegacyIE` ; `Strict` garde son comportement (texte conservé, `UnsupportedElement`). Écarts et précisions :

- **Modèle :** `TableNode` (grille déjà placée : lignes, colonnes, largeurs de colonnes, légende) et `TableCellNode` (ligne, colonne, étendues, `th`, alignement vertical, fond, largeur, remplissage, blocs), tous internes. Le placement suit l'algorithme HTML (colonne libre suivante, `rowspan` des lignes précédentes) et ne produit jamais de chevauchement, ce que QuestPDF refuserait. Le code vit dans `HtmlConverter.Tables.cs` (la classe devient `partial`).
- **Normalisation à la conversion :** comme en B1 (§17), pas de passe arbre vers arbre : `table tr td th` sont traduits pendant la conversion. `thead`, `tbody`, `tfoot` sont transparents et gardent l'ordre du document (IE et les navigateurs rangent `tfoot` en bas ; non reproduit). Leurs attributs sont ignorés (`Info`).
- **Blocs et styles dans les cellules :** chaque cellule reçoit sa propre cible de blocs, vide de tout paragraphe ou style ouvert ; un `<td><div>a</div><div>b</div></td>` reste deux blocs (défaut n° 3 de l'audit corrigé). Les styles de texte posés autour de la table (`<b><table>`) sont hérités dans les cellules et se ferment après elle ; un style ouvert dans une cellule ne passe pas à la suivante. L'alignement du texte hérité de `div align`/`center` n'est **pas** transmis aux cellules (comportement IE en mode quirks) ; un tableau à `width` inférieure à 100 % dans un `center` est en revanche centré.
- **Attributs :** `border` (px, vide = 1, borné à 20 px), `cellpadding` (px, 1 px par défaut, borné à 20 px), `bgcolor` (mêmes couleurs que B3, `RRGGBB` sans dièse accepté), `width` (px ou % jusqu'à 100 %, borné à 2 000 pt), `align` sur `table` (`left center right`) puis sur `tr`, `td`, `th`, `valign` (`top middle bottom`, `baseline` = `top`) sur `tr`, `td`, `th`. Un attribut de ligne s'applique aux cellules qui n'ont pas le leur ; `th` est gras et centré sauf indication contraire. Valeur invalide : `UnsupportedAttribute` (`table[border]`, `td[valign]`…) ou `UnsupportedStyle` (`bgcolor:invalid`), attribut ignoré. `cellspacing`, `height`, `nowrap`, `summary` : `Info` seulement.
- **`col` et `colgroup` :** `width` et `span` ; une largeur de `colgroup` vaut pour ses `col` sans largeur, ou pour `span` colonnes s'il n'en contient pas. À défaut, la largeur de la première cellule à `colspan` 1 de la colonne est retenue. Les `col` au-delà des colonnes réellement occupées par des cellules sont ignorés.
- **`style` des tables :** `table`, `tr`, `td`, `th` lisent `background-color`, `background` (couleur), `width`, `text-align`, `vertical-align` (nouveau, cellules seulement) et les propriétés de texte de B3 ; `padding` sur une cellule (borné à 15 pt, `padding:out-of-range`). `margin` et toute bordure (`border*`) sont ignorés avec `UnsupportedStyle` : seul l'attribut `border` de la table trace des filets. `padding` et `width` sur `tr`, `padding` sur `table` : `UnsupportedStyle`.
- **Rendu :** `Table` de QuestPDF, colonnes en largeur fixe (points) ou relatives (pourcentages, colonnes libres qui se partagent le reste ; les largeurs fixes cumulées sont ramenées à 480 pt au plus). Sans `width`, le tableau occupe toute la largeur disponible : IE l'ajustait au contenu, ce que QuestPDF ne permet pas (pas de largeur de colonne automatique). `width` en pourcentage ou en points réduit le tableau, positionné selon `align`. Bordure grise (`#808080`) : N px à l'extérieur, 1 px entre cellules ; les emplacements sans cellule sont rendus (bordure et fond) pour une grille continue, sauf au-delà de 50 000 emplacements. Les cellules sont centrées verticalement par défaut (IE). Pas de répétition d'en-tête de page, pas de `ShowEntire` (palier C). La légende (`caption`, centrée) et tout contenu égaré dans la table (script, texte) sont rendus au-dessus ; une table sans cellule ne garde que ce contenu.
- **Cas tolérants :** `tr`, `td` ou `th` sans `table` sont supprimés par l'analyse HTML5 (comme un navigateur) : le texte est conservé, mais deux cellules voisines se retrouvent accolées (`<td>a</td><td>b</td>` donne `ab`) et **aucun diagnostic** n'est produit, la balise n'existant plus dans le DOM. Le texte et les blocs placés directement dans une `table` sont déplacés avant elle par le même algorithme (ordre du document non conservé). Cellules manquantes : aucun diagnostic (HTML normal). `colspan`/`rowspan` non entier, nul ou négatif : 1 avec `UnsupportedAttribute` ; `rowspan` au-delà du tableau : ramené aux lignes existantes sans diagnostic ; plus de 64 colonnes ou 1 000 lignes d'étendue : `LimitExceeded` (`colspan`, `rowspan`).
- **Limites :** `HtmlParseOptions.MaxTableCells` (public, 10 000, §8) ; internes : 64 colonnes, 2 000 lignes, 5 tables imbriquées (`table-depth`). Dépasser les cellules, colonnes ou lignes replie le contenu des cellules en trop dans la dernière cellule (`LimitExceeded` `MaxTableCells`, `MaxTableColumns`, `MaxTableRows`) : le texte n'est jamais perdu. `colspan` réduit par un `rowspan` précédent : `TextDegradation` `colspan-overlap`. Le nombre final de lignes est borné à 2 000 : une cellule rencontrée après la limite est repliée dans la dernière (ou, s'il n'y en a pas encore, placée sur la dernière ligne autorisée), et les `rowspan` sont ramenés à cette borne ; les `tr` au-delà de la limite produisent `LimitExceeded` `MaxTableRows` même vides. Un `style="vertical-align"` sur `table` est signalé (`UnsupportedStyle`). `MaxDepth` reste appliqué (`table`, `tbody`, `tr` et `td` comptent chacun un niveau). Comme pour les listes et les boîtes, un conteneur très étroit peut encore faire échouer la mise en page QuestPDF (largeurs fixes, remplissages) ; les valeurs sont bornées pour qu'une page courante ne le fasse pas.
- **Tests :** `TableTests` (arbres, diagnostics, limites, préfixes tronqués, largeurs extrêmes), deux documents de corpus inventés (`planning-benevoles`, `tableau-budget`, style Word/MSHTML) et 8 snapshots PNG `Table_*` à valider visuellement. Aucun snapshot existant n'est modifié ; le test `Tables_are_not_part_of_this_tier_and_keep_their_text` (B1) est supprimé car la propriété qu'il vérifiait n'est plus vraie en `LegacyIE` (couvert pour `Strict` par `Tables_stay_unsupported_in_the_strict_profile`).
