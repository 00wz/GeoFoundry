# GeoFoundry

GeoFoundry builds 3D maps in Unity from MVT vector tiles and DEM elevation data. Built-in handlers cover all
16 layers of the OpenMapTiles schema, including roads, buildings, labels and icons. Implement your own layer
handlers to support other schemas. Geometry generation uses Burst and the Job System, including in WebGL builds.

- **Documentation** — [Documentation~/index.md](Documentation~/index.md): requirements, installation, setup, Web builds,
  extension points, diagnostics.
- **Runtime architecture** — [Mermaid diagram and component guide](Documentation~/architecture.md).
- **Repository** — https://github.com/00wz/GeoFoundry
- **Changelog** — [CHANGELOG.md](CHANGELOG.md)

Start with the [Innsbruck sample](Samples~/Innsbruck/README.md): a configured
local map, terrain and editable preset copies imported through Package Manager.
It requires Input System and includes regional map data.
