<div align="right">
  <b>English</b> · <a href="README.de.md">Deutsch</a>
</div>
# Evolve

![Evolve Cover](Covers.png)

A **3D pixel-art procedural world & evolution simulator** built in **Unity (C# / URP)**.  
Instead of pre-authored maps or static character models, both the planet and its creatures are generated procedurally—from elevation, climate, and river hydrology down to creature meshes, organs, and survival traits.

[![Itch.io](https://img.shields.io/badge/Play%20Demo%20on%20Itch.io-%23FF0B34?style=for-the-badge&logo=Itch.io&logoColor=white)](https://boredvoidater.itch.io/evolve)
[![Unity](https://img.shields.io/badge/Unity-URP%20%7C%20C%23-000000?style=for-the-badge&logo=unity&logoColor=white)](#tech-stack--architecture)
[![License](https://img.shields.io/github/license/finn-degen-dev/Evolve?style=for-the-badge)](./LICENSE)

---

## Key Features

### 1. Procedural World & Hydrology Simulation
![World Generation Subcover](Subcovers.png)

* **Climate & Biome Generation:** Hex-grid terrain classified by elevation, moisture, and latitude (including polar ice caps and multi-variant biome textures).
* **Dynamic Rivers & Waterfalls:** Rivers flow downhill from high-altitude springs to the ocean, carving waterfalls across cliff drops and increasing local moisture (transforming surrounding arid tiles into lush vegetation).

![World Impressions](Devlogs/devlog7.png)
![Fixed Poles and Depth Water Shading](Devlogs/devlog2.png)
![Rivers and Ice Waterfalls](Devlogs/devlog3.png)

---

### 2. Custom Pixel-Art Rendering & Shaders (URP)
* **Depth-Based Water & Underwater Zones:** Banded water shading, animated shoreline foam on shallow sand tiles, and dithered depth transitions for underwater ecosystems where evolution begins.
* **Performance Optimization (Culling):** Distance-based dithered foliage culling to keep dense hex-tile vegetation fast.

| Shoreline Foam | Underwater Ecosystems | Distance Foliage Culling |
| :---: | :---: | :---: |
| ![Shoreline Foam](Devlogs/devlog9.png) | ![Underwater Ecosystems](Devlogs/devlog8.png) | ![Distance Foliage Culling](Devlogs/devlog5.png) |

---

### 3. Procedural Creatures, Organs & Survivability
* **Runtime 3D Mesh Generation:** Parametric creature body plans (e.g., Biped, Spider, Centipede, Lizard, Tentacle) with blended limb/shoulder geometry and procedural surface traits (**fur, scales, frills, multiple eyes, teeth**).
* **Organ & Energy Trade-Offs:** Sensory and combat organs (*vision range, hearing range, bite damage*) scale creature capabilities at the cost of higher energy consumption and mass/speed adjustments.
* **Survivability Heuristics:** Aposematic **warning ratings** (e.g., predator coloration) vs. **attractiveness ratings**, plus physiological states like adrenaline speed bursts.

![Procedural Creature Traits: Fur, Frill and Scales](Devlogs/devlog10.png)

---

## Tech Stack & Architecture

* **Engine & Language:** Unity (Universal Render Pipeline), C#
* **Core Systems:**
  * Procedural hex-grid world, biome & hydrology generator
  * Runtime procedural 3D creature mesh & trait assembly
  * Custom URP pixel-art shaders (depth-banded water, shoreline foam, dithered culling/underwater)

---

## Demo & License

* **Playable Build:** [boredvoidater.itch.io/evolve](https://boredvoidater.itch.io/evolve)
* **License:** See [LICENSE](./LICENSE)
