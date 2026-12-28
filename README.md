# Paths Enhanced

Build pedestrian shortcuts, stairways and overpasses in **Cities: Skylines II**. Draw a route with the game's path tool, then click any section to change its shape, materials or lighting.

**[Get Paths Enhanced on Paradox Mods](https://mods.paradoxplaza.com/mods/172805/Windows)** · Version 1.4.1 · Game version 1.7.x · [Report a bug](https://github.com/danielNZ27/Paths-Enhanced/issues)

![A three-way pedestrian overpass with stairs and a wide, furnished deck above a road](Paths%20Enhanced/Properties/Images/PedestrianOverpass.jpg)

## What's new in 1.4.1

The redesigned editor shows which sections you’re editing at the top. **Path type** now has three buttons, and the style galleries show more choices at once. A checkmark identifies the current design. Existing paths, designs and saved groups stay the same.

Use **Tab** to move between buttons and **Enter** or **Space** to activate the highlighted button. Unavailable actions appear dimmed and are skipped when tabbing.

## Build your first overpass

1. Subscribe on Paradox Mods and enable **Paths Enhanced** in your active playset.
2. Open **Pathways → Paths Enhanced**. Draw a sloping approach from each sidewalk, leaving enough height for traffic to pass underneath.
3. Join the raised ends with a level span. Leave room at each turn for a square landing.
4. Switch to the normal cursor and click a section to open the editor. Under **Path type**, choose **Stairs** for each approach and **Overpass/Path** for the span. **Stairs** is disabled on level sections.
5. Choose **Done** to keep your edits. Use **Revert** before closing the editor to undo design changes.

Changing mode keeps the endpoints where you drew them. If the deck is too low to cross a road, raise the route when drawing it.

| Mode | What it does |
| --- | --- |
| **Auto** | Chooses steps or a smooth path based on the slope. This is the default. |
| **Stairs** | Adds steps to a sloped section. |
| **Overpass/Path** | Keeps the surface smooth, including ramps and raised spans. |

## Save a group

Click a section. Under **Selection**, choose **Select all connected paths**, then **Group selected paths**. The group is saved with your city. Click any member to bring the whole selection back.

For example, change the lighting across a bridge while keeping the stairs and deck in different finishes. **Edit this section only** lets you adjust one member without breaking the group. **Ungroup paths** leaves every section in place.

## Design the route

| Feature | Options |
| --- | --- |
| Width | Drag the **L** or **R** handle to adjust one edge, or widen both sides together. Width ranges from 2 to 8 metres in 0.5 metre steps. |
| Materials | Search 160 finishes and choose separate materials for the deck, handrails, supports and furniture. |
| Handrails and supports | Choose from eight rail options and six support options. Space supports 4–40 metres apart or place them at the ends only. |
| Furniture | Add benches and planters to level sections with at least 4 metres of width and clear length. At 6.5 metres wide, you can add a middle row. |
| Lighting | Choose modern lights, lanterns or bollards. Adjust colour, density and placement independently of the furniture. |

Use **Copy design** and **Paste design** to reuse a look without moving or resizing the destination section. To match a whole route, choose **Apply current design to all connected paths**. Each section keeps its width, position and path type.

To try different materials and lights together, open **Randomize**, choose **Clear all**, then tick **Surface** and **Lighting**. The counter should read **2 of 5 options selected**. Press **Randomize selected** as many times as you like. Handrails, supports and furniture keep their current designs.

| [Path editor](Paths%20Enhanced/Properties/Images/PathEditor.png) | [Finish picker](Paths%20Enhanced/Properties/Images/FinishPicker.png) |
| --- | --- |
| ![Path editor with furniture and row settings](Paths%20Enhanced/Properties/Images/PathEditor.png) | ![Material search and finish previews](Paths%20Enhanced/Properties/Images/FinishPicker.png) |

## Previous update · 1.4

- Saved groups let you select a whole route with one click.
- At right-angle turns with enough room, the stairs own the full landing and the deck meets it along a straight edge.
- Joining a span to stairs built first no longer leaves a folded section at the corner.
- Placement checks block paths through traffic lanes at road level. Handrails stop at the sidewalk edge.

Tight turns, steep terrain and crowded junctions can still leave small gaps. When [reporting a problem](https://github.com/danielNZ27/Paths-Enhanced/issues/new), include a screenshot, the order you built the sections, and your game and mod versions.

## Build from source

On Windows, install the Cities: Skylines II modding toolchain, the .NET Framework 4.8 targeting pack and a .NET SDK that can build .NET 8 projects. The toolchain supplies the game assemblies and MSBuild files. Check that `CSII_TOOLPATH`, `CSII_MANAGEDPATH` and `CSII_LOCALMODSPATH` are set before opening a new terminal.

Open [Paths Enhanced.slnx](Paths%20Enhanced.slnx) in Visual Studio or run the following from the repository root. The default build deploys to the game's local mods directory. Disable the subscribed copy when testing a local build.

```powershell
dotnet build "Paths Enhanced/Paths Enhanced.csproj" -c Release
```

Run the geometry and save-data checks with .NET and the editor checks with Node.js. The editor checks use only built-in Node modules.

```powershell
dotnet run --project tests/GeometryChecks.csproj -c Release
node tests/PanelChecks.js
```

The `Automatic_Stairs` namespace and original prefab identifier are retained for existing saves. The generated finish textures are checked in, so a normal build does not need to regenerate them.

## License

[MIT](LICENSE) © 2026 danielNZ27. Developed with AI assistance.
