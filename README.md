# Mert's ToolBox

A comprehensive suite of procedural road creation tools for **Cities: Skylines II**. Precision meets performance with robust, procedural roadways.

---

## Included Tools

* **Perfect Shape:** Create mathematically perfect circular and polygonal roads with real-time adjustments.
* **Procedural Helix:** Build complex, multi-level spiral interchanges with customizable turns, clearance, and radius.
* **Soft Block:** Construct smooth, continuous rectangular road networks with border radius.
* **Smart Grid:** Generate extensive, perfectly aligned road grids instantly with adjustable rows, columns, and block dimensions.
* **Quick Span:** Generate elevated spans, overpasses, and underpasses from parametric ramp lengths, span length, and elevation.

---

## Core Features

* Rebuilt from the ground up utilizing **Unity DOTS/ECS** for zero-flicker, instantaneous live previews.
* **Flawless Snapping:** Deep integration with the vanilla snapping engine (`Node`, `Edge`, `Area`) for pixel-perfect road connections.
* **Real-Time Cost Preview:** Accurate, highly synchronized deferred cost calculations before placement.
* **Dynamic Controls:** Precise parameter adjustments (e.g., `Ctrl + Mouse Wheel`) on the fly.
* **Native UI Integration:** Seamlessly integrated into the game's standard tool panel.
* Supports custom roads.
* **Preset System** to keep favorite parameters and use them later.
* **Undo / Redo** support to revert or reapply parameter changes.

---

## Usage

1. Select a standard road network from the vanilla menu.
2. Activate your desired tool (**Perfect Shape**, **Procedural Helix**, **Soft Block**, **Smart Grid**, or **Quick Span**) from the tool panel.
3. Adjust parameters (size, elevation, turns, etc.) using the in-panel controls.
4. Click to place the procedural shape into your city.

---

## Compatibility

Currently optimized for standard road types. Some specialized networks (such as bridges, dirt roads, and pedestrian paths) are intentionally restricted to maintain strict geometric consistency.