# M12 — Documentation integration

**Status:** Complete  
**Branch:** `feature/visual-architecture-documentation`

## 1. Canonical source

The visual architecture set is maintained in `Docs/architecture/` as Markdown with Mermaid source. The directory README is the milestone tracker, reading guide and diagram convention reference. These source files remain the canonical material; generated wiki files are never edited manually.

## 2. Repository navigation

The guide is discoverable from three places:

- The repository-root `README.md` Documentation table links to the visual architecture index.
- `Docs/ARCHITECTURE.md` links to the detailed visual guide as a companion to the existing narrative architecture document.
- `Docs/architecture/README.md` links to each milestone deliverable and tracks completion.

## 3. Generated wiki integration

The existing `.github/workflows/wiki.yml` workflow runs on pushes to `master` and on manual dispatch. It copies selected source documentation into the generated `wiki/` directory and publishes that directory using the existing wiki action.

The workflow now also copies `Docs/architecture/WIKI.md` to `wiki/VISUAL_ARCHITECTURE.md`. This is a landing page with links back to the canonical repository Markdown files. The links deliberately target `master`, so they resolve after the feature branch is reviewed and merged. The source `Docs/_Sidebar.md` adds a Visual Architecture entry; the workflow copies that sidebar during publication.

The wiki receives an index rather than duplicate copies of all architecture diagrams. This avoids maintaining a second copy of the material and avoids breaking repository-relative source links when Markdown is rendered in the wiki.

## 4. Publication behavior

- No generated `wiki/` files are edited in this change.
- The workflow remains restricted to `master` pushes and manual dispatch; feature-branch commits do not publish the wiki.
- A future push to `master` or manual workflow dispatch will regenerate the wiki landing page and sidebar from the source files.
- The workflow has not been run from this feature branch. Its publication behavior remains to be confirmed by the repository's normal CI/GitHub Actions after merge or manual dispatch.

## 5. Final milestone status

M1–M12 are documented as complete. M9's documentation milestone is complete with an explicit implementation gap: cloud servers remain absent from the current rewrite. This does not claim the feature itself is implemented.

## Integration references

- [Repository README](../../README.md)
- [Architecture overview](../ARCHITECTURE.md)
- [Wiki sidebar source](../_Sidebar.md)
- [Wiki publication workflow](../../.github/workflows/wiki.yml)
- [Generated-wiki landing page source](WIKI.md)
