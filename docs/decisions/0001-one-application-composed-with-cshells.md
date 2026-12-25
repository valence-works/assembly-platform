# 1. One application, composed with CShells

25 December 2026 · Accepted

Assembly is one deployable application split into modules. Separate services would add failure modes
before there is load to justify them.

Each module is a [CShells](https://github.com/valence-works/cshells) feature, and all of them run in one
shell. CShells gives us feature discovery, dependencies between features and settings per feature.

- Organizations are rows, not shells. A shell each would add a container and lifecycle with no benefit yet.
- CShells does not enforce module boundaries. The architecture tests do.
- Only a module's `Feature` class refers to CShells, so leaving it later would touch one file per module.

## What we learned while proving it

- Endpoints appear when a shell activates. .NET's build-time OpenAPI generator never activates one and
  leaves them out, so `describe-api` starts the server briefly and writes the file itself.
- The API description does not see services registered in a shell. Endpoints mark them `[FromServices]`,
  and a test checks every request body in the description.
- Stopping the server waits for open shell scopes. Host code keeps each scope short.
- The code namespace is `AssemblyPlatform`, because `Assembly` collides with `System.Reflection.Assembly`.
