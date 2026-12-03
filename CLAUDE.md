@AGENTS.md

## Claude Code notes

- The project guide above is the single source of truth; keep it model-neutral. Put Claude-only hints here.
- Cloud sandbox: `source /opt/godot/env.sh`, build with `./tools/build.sh` (offline NuGet), run headless Godot only.
  Screenshots need `xvfb-run` (see AGENTS.md §2) and must be looked at – tests do not check the UI.
- Delegating: give a sub-agent the relevant AGENTS.md section and CODEMAP entries instead of re-exploring the repo.
- Before finishing: build, `--run-tests`, `python3 tools/gen_codemap.py`, English commit message, push to `main`.
