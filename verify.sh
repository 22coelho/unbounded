#!/usr/bin/env bash
# verify.sh -- the project's definition of done, in one command.
#
#   ./verify.sh            rebuild the scene, then run both test suites
#   ./verify.sh scene      rebuild Assets/_Project/Scenes/Main.unity
#   ./verify.sh tests      run the EditMode and PlayMode suites
#   ./verify.sh editmode   run the fast suite (the pre-push hook runs this)
#   ./verify.sh playmode   run the suite that drives the circuit
#   ./verify.sh capture    record a clip from the built macOS player
#   ./verify.sh status     show whether the last run still matches HEAD
#
# Unity is pinned to 6000.6.9f1. Override the binary with UNITY=/path/to/Unity.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
UNITY="${UNITY:-/Applications/Unity/Hub/Editor/6000.6.9f1/Unity.app/Contents/MacOS/Unity}"
LOGS="$ROOT/Logs/verify"
STAMP="$LOGS/stamp"
mkdir -p "$LOGS"

if [ ! -x "$UNITY" ]; then
  echo "verify: Unity not found at $UNITY" >&2
  echo "        install 6000.6.9f1, or set UNITY=/path/to/Unity" >&2
  exit 1
fi

usage() {
  sed -n '2,11p' "${BASH_SOURCE[0]}" | sed 's/^# \{0,1\}//'
}

stamp_get() {
  [ -f "$STAMP" ] || return 1
  sed -n "s/^$1=//p" "$STAMP" | head -n 1
}

stamp_set() {
  local key="$1" value="$2" tmp
  tmp="$(mktemp)"
  if [ -f "$STAMP" ]; then
    grep -v "^$key=" "$STAMP" > "$tmp" || true
  fi
  printf '%s=%s\n' "$key" "$value" >> "$tmp"
  mv "$tmp" "$STAMP"
}

stamp_meta() {
  local commit tree
  commit="$(git -C "$ROOT" rev-parse HEAD 2>/dev/null || echo unknown)"
  if [ -z "$(git -C "$ROOT" status --porcelain --untracked-files=no 2>/dev/null)" ]; then
    tree=clean
  else
    tree=dirty
  fi
  stamp_set commit "$commit"
  stamp_set tree "$tree"
  stamp_set time "$(date -u +%Y-%m-%dT%H:%M:%SZ)"
}

require_no_editor() {
  if pgrep -if "Unity.*-projectpath.*${ROOT}" >/dev/null 2>&1; then
    echo "verify: the Unity editor has this project open." >&2
    echo "        Close it, or run './verify.sh status' to inspect the last run." >&2
    exit 1
  fi
}

show_status() {
  if [ ! -f "$STAMP" ]; then
    echo "verify: no stamp yet; run ./verify.sh"
    return 1
  fi

  local commit tree time editmode playmode scene head current_tree state
  commit="$(stamp_get commit || true)"
  tree="$(stamp_get tree || true)"
  time="$(stamp_get time || true)"
  editmode="$(stamp_get editmode || true)"
  playmode="$(stamp_get playmode || true)"
  scene="$(stamp_get scene || true)"
  head="$(git -C "$ROOT" rev-parse HEAD 2>/dev/null || echo unknown)"
  if [ -z "$(git -C "$ROOT" status --porcelain --untracked-files=no 2>/dev/null)" ]; then
    current_tree=clean
  else
    current_tree=dirty
  fi

  if [ "$commit" = "$head" ] && [ "$tree" = "clean" ] && [ "$current_tree" = "clean" ]; then
    state="valid for HEAD"
  elif [ "$commit" = "$head" ] && [ "$tree" = "dirty" ] && [ "$current_tree" = "dirty" ]; then
    state="ran on a dirty tree; commit matches HEAD, re-run after committing for a clean stamp"
  elif [ "$commit" != "$head" ]; then
    state="STALE (stamp is for ${commit:0:12} $tree; HEAD is ${head:0:12} $current_tree)"
  else
    state="STALE (tree changed since the run: stamp $tree, now $current_tree)"
  fi

  printf 'last verify: %s\n' "${time:-unknown}"
  printf '  commit:   %s\n' "${commit:-unknown}"
  printf '  scene:    %s\n' "${scene:-not run}"
  printf '  editmode: %s\n' "${editmode:-not run}"
  printf '  playmode: %s\n' "${playmode:-not run}"
  printf '  state:    %s\n' "$state"
}

run_scene() {
  require_no_editor
  echo "==> building the main scene"
  "$UNITY" -batchmode -quit -projectPath "$ROOT" \
    -executeMethod Unbounded.Editor.MainSceneBuilder.Build \
    -logFile "$LOGS/scene.log"
  if ! git -C "$ROOT" diff --quiet -- Assets/_Project/Scenes/Main.unity; then
    echo "    Main.unity is generated: inspect with Tools/scene-diff, discard with"
    echo "    git checkout -- Assets/_Project/Scenes/Main.unity"
  fi
  echo "    ok (log: Logs/verify/scene.log)"
  stamp_meta
  stamp_set scene ok
}

run_tests() {
  local platform="$1"
  local xml="$LOGS/$platform.xml"
  local status=0
  local key
  key="$(printf '%s' "$platform" | tr '[:upper:]' '[:lower:]')"

  require_no_editor
  rm -f "$xml"
  echo "==> $platform tests"
  "$UNITY" -batchmode -projectPath "$ROOT" -runTests \
    -testPlatform "$platform" -testResults "$xml" \
    -logFile "$LOGS/$platform.log" || status=$?

  if [ ! -f "$xml" ]; then
    echo "    no results written -- see Logs/verify/$platform.log" >&2
    stamp_meta
    stamp_set "$key" "FAILED (no results)"
    return 1
  fi

  local total failed
  total="$(sed -n 's/.*<test-run[^>]* total="\([0-9]*\)".*/\1/p' "$xml" | head -n 1)"
  failed="$(sed -n 's/.*<test-run[^>]* failed="\([0-9]*\)".*/\1/p' "$xml" | head -n 1)"

  if [ "$status" -ne 0 ] || [ "${failed:-1}" -ne 0 ]; then
    echo "    FAILED: ${failed:-?} of ${total:-?} (log: Logs/verify/$platform.log)" >&2
    stamp_meta
    stamp_set "$key" "FAILED ${failed:-?}/${total:-?}"
    return 1
  fi

  echo "    ok: ${total:-?} passed"
  stamp_meta
  stamp_set "$key" "${total:-?} passed"
}

run_capture() {
  local app="$ROOT/Builds/macOS/Unbounded.app/Contents/MacOS/Unbounded"
  local out="${CAPTURE_DIR:-$LOGS/capture}"
  local seconds="${CAPTURE_SECONDS:-10}"
  local session=$((seconds / 60 + 2))

  if [ ! -x "$app" ]; then
    echo "verify: no macOS player at Builds/macOS/Unbounded.app" >&2
    echo "        build it with Unbounded > Build macOS Player first" >&2
    exit 1
  fi

  rm -rf "$out"
  echo "==> capturing ${seconds}s of gameplay to $out"
  "$app" -captureClip -capturePath "$out" \
    -captureSeconds "$seconds" -sessionMinutes "$session"

  local frames
  frames="$(find "$out" -name 'frame-*.jpg' 2>/dev/null | wc -l | tr -d ' ')"
  if [ "$frames" -eq 0 ]; then
    echo "    no frames captured -- see the player log" >&2
    return 1
  fi
  echo "    ok: $frames frames"
}

case "${1:-all}" in
  all)
    run_scene
    run_tests EditMode
    run_tests PlayMode
    ;;
  scene) run_scene ;;
  tests)
    run_tests EditMode
    run_tests PlayMode
    ;;
  editmode|EditMode) run_tests EditMode ;;
  playmode|PlayMode) run_tests PlayMode ;;
  capture) run_capture ;;
  status) show_status ;;
  -h|--help|help) usage ;;
  *)
    usage >&2
    exit 2
    ;;
esac
