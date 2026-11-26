<div align="right">
  <a href="https://github.com/finn-degen-dev/Evolve">English</a> · <b>Deutsch</b>
</div>
# Evolve

![Evolve Cover](Covers.png)

Ein **prozeduraler 3D-Pixel-Art-Welt- & Evolutionssimulator**, entwickelt in **Unity (C# / URP)**.  
Statt vorgefertigter Karten oder statischer Charaktermodelle werden sowohl der Planet als auch seine Kreaturen vollständig prozedural generiert – von Höhenprofil, Klima und Flusshydrologie bis hin zu Kreaturen-Meshes, Organen und Überlebensmerkmalen.

[![Itch.io](https://img.shields.io/badge/Demo%20auf%20Itch.io-%23FF0B34?style=for-the-badge&logo=Itch.io&logoColor=white)](https://boredvoidater.itch.io/evolve)
[![Unity](https://img.shields.io/badge/Unity-URP%20%7C%20C%23-000000?style=for-the-badge&logo=unity&logoColor=white)](#tech-stack--architektur)
[![License](https://img.shields.io/github/license/finn-degen-dev/Evolve?style=for-the-badge)](./LICENSE)

---

## Hauptfunktionen

### 1. Prozedurale Welt- & Hydrologie-Simulation
![World Generation Subcover](Subcovers.png)

* **Klima- & Biom-Generierung:** Hex-Grid-Terrain klassifiziert nach Höhe, Feuchtigkeit und Breitengrad (inklusive Polkappen und mehrstufiger Biom-Texturvariation).
* **Dynamische Flüsse & Wasserfälle:** Flüsse fließen von Hochlandquellen bergab zum Ozean, bilden Wasserfälle an Klippen und erhöhen die lokale Feuchtigkeit (wodurch umliegende trockene Felder in dichte Vegetation übergehen).

![Welt-Impressionen](Devlogs/devlog7.png)
![Polkappen und tiefenbasiertes Water-Shading](Devlogs/devlog2.png)
![Flüsse und Eis-Wasserfälle](Devlogs/devlog3.png)

---

### 2. Custom Pixel-Art-Rendering & Shader (URP)
* **Tiefenbasiertes Wasser & Unterwasserzonen:** Abgestuftes Water-Shading, animierter Küstenschaum auf flachen Sandfeldern und geditherte Tiefenübergänge für Unterwasser-Ökosysteme.
* **Performance-Optimierung (Culling):** Distanzbasiertes, gedithertes Foliage-Culling für performante Darstellung dichter Vegetation.

| Küstenschaum | Unterwasser-Ökosysteme | Distanz-Foliage-Culling |
| :---: | :---: | :---: |
| ![Shoreline Foam](Devlogs/devlog9.png) | ![Underwater Ecosystems](Devlogs/devlog8.png) | ![Distance Foliage Culling](Devlogs/devlog5.png) |

---

### 3. Prozedurale Kreaturen, Organe & Überlebensfähigkeit
* **Runtime-3D-Mesh-Generierung:** Parametrische Baupläne (z. B. Biped, Spinne, Tausendfüßer, Echse, Tentakel) mit nahtlosen Gliedmaßen-/Schulterübergängen und prozeduralen Oberflächenmerkmalen (**Fell, Schuppen, Kragen, multiple Augen, Zähne**).
* **Organ- & Energie-Abwägungen:** Sensorik- und Kampforgane (*Sichtweite, Hörreichweite, Bissschaden*) verbessern Fähigkeiten auf Kosten von höherem Energieverbrauch sowie angepasster Masse und Geschwindigkeit.
* **Überlebens-Heuristiken:** Aposematische **Warnwirkung** (z. B. rote Raubtierfärbung) vs. **Attraktivität**, ergänzt durch physiologische Zustände wie Adrenalin-Sprints.

![Prozedurale Kreaturenmerkmale: Fell, Kragen und Schuppen](Devlogs/devlog10.png)

---

## Tech-Stack & Architektur

* **Engine & Sprache:** Unity (Universal Render Pipeline), C#
* **Kernsysteme:**
  * Prozeduraler Hex-Grid-Welt-, Biom- & Hydrologie-Generator
  * Runtime-Mesh- & Merkmalsgenerierung für Kreaturen
  * Eigene URP-Pixel-Art-Shader (tiefenbasiertes Wasser, Küstenschaum, gedithertes Culling & Unterwasser)

---

## Demo & Lizenz

* **Spielbarer Build:** [boredvoidater.itch.io/evolve](https://boredvoidater.itch.io/evolve)
* **Lizenz:** Siehe [LICENSE](./LICENSE)
