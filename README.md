# Coldwire.QuestPDF.Html

Bibliothèque .NET destinée à insérer du HTML dans des documents [QuestPDF](https://www.questpdf.com/).

> **État :** phase de conception. Aucun code de production, aucun package NuGet publié.
> La spécification proposée se trouve dans [`docs/superpowers/specs/`](docs/superpowers/specs/).

## Objectif

Rendre un fragment HTML dans un document QuestPDF, de manière fidèle au texte visible et observable (diagnostics), sans moteur de navigation ni conversion HTML vers PDF.

Le projet est complémentaire de [Coldwire.Rtf2Html](https://github.com/tbolon/Coldwire.Rtf2Html) : celui-ci convertit du RTF en fragment HTML restreint, celui-là rend ce fragment (ou un HTML hérité plus large) dans QuestPDF.

## Licences

- Ce dépôt : MIT (voir `LICENSE`).
- QuestPDF n'est pas couvert par cette licence. Son éventuelle licence commerciale reste à la charge de l'application finale, qui doit configurer `QuestPDF.Settings.License`. Voir la spécification.

## Structure

- `docs/superpowers/specs/` : spécifications (statut indiqué en tête de chaque document).
- `spike/` : expériences jetables, présentes uniquement sur la branche `spike/html-parser-comparison`.
