#!/usr/bin/env bash
# verify.sh -- the project's definition of done, in one command.
#
#   ./verify.sh            rebuild the scenes, run both suites, then show status
#   ./verify.sh scene      rebuild the scene of every track
#   ./verify.sh tests      run the EditMode and PlayMode suites
#   ./verify.sh editmode   run the fast suite (the pre-push hook runs this)
#   ./verify.sh playmode   run the suite that drives the circuit
#   ./verify.sh capture    record a clip from the built macOS player
#   ./verify.sh status     exit 0 only if both suites passed on this exact HEAD
#
# Unity is pinned to 6000.6.9f1. Override the binary with UNITY=/path/to/Unity.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
UNITY="${UNITY:-/Applications/Unity/Hub/Editor/6000.6.9f1/Unity.app/Contents/MacOS/Unity}"
LOGS="$ROOT/Logs/verify"
STAMP="$LOGS/stamp"
SCENES="Main NeonHarbour RedCanyon FrostPass PalmCoast"

scene_path() {
  echo "Assets/_Project/Scenes/$1.unity"
}
mkdir -p "$LOGS"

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

head_commit() {
  git -C "$ROOT" rev-parse HEAD 2>/dev/null || echo unknown
}

# Everything uncommitted that a suite could see: edits to tracked files, and
# untracked files where Unity compiles or loads them. Unity's test runner can
# leave its own InitTestScene files behind; those change nothing.
tree_changes() {
  git -C "$ROOT" status --porcelain --untracked-files=no 2>/dev/null \
    || echo "git status failed"
  git -C "$ROOT" ls-files --others --exclude-standard \
    -- Assets Packages ProjectSettings 2>/dev/null \
    | grep -Ev '^Assets/InitTestScene[^/]*\.unity(\.meta)?$' || true
}

# Notes what a step is about to run on. Its result belongs to this commit, not
# to whatever HEAD is by the time the step ends.
step_begin() {
  STEP_COMMIT="$(head_commit)"
  STEP_CHANGES="$(tree_changes)"
}

# The tree the step ran on: clean, dirty, or changed while it ran.
step_tree() {
  if [ "$(head_commit)" != "$STEP_COMMIT" ] \
    || [ "$(tree_changes)" != "$STEP_CHANGES" ]; then
    echo changed
  elif [ -n "$STEP_CHANGES" ]; then
    echo dirty
  else
    echo clean
  fi
}

# Records a result with the commit and tree it came from, so running one step
# never passes off another step's older result as its own.
stamp_result() {
  local tree
  tree="$(step_tree)"
  stamp_set commit "$STEP_COMMIT"
  stamp_set tree "$tree"
  stamp_set time "$(date -u +%Y-%m-%dT%H:%M:%SZ)"
  stamp_set "$1" "$2"
  stamp_set "${1}_commit" "$STEP_COMMIT"
  stamp_set "${1}_tree" "$tree"
}

require_unity() {
  if [ ! -x "$UNITY" ]; then
    echo "verify: Unity not found at $UNITY" >&2
    echo "        install 6000.6.9f1, or set UNITY=/path/to/Unity" >&2
    exit 1
  fi

  if pgrep -if "Unity.*-projectpath.*${ROOT}" >/dev/null 2>&1; then
    echo "verify: the Unity editor has this project open." >&2
    echo "        Close it, or run './verify.sh status' to inspect the last run." >&2
    exit 1
  fi
}

# Why a suite's result does not vouch for HEAD, or nothing when it does. Stamps
# from before each suite recorded its own commit cannot show where a result
# came from, so they count as unknown.
suite_problem() {
  local suite="$1" head="$2" result commit tree
  result="$(stamp_get "$suite" || true)"
  commit="$(stamp_get "${suite}_commit" || true)"
  tree="$(stamp_get "${suite}_tree" || true)"

  if [ -z "$result" ]; then
    echo "$suite has not run"
  elif [[ ! "$result" =~ ^[1-9][0-9]*\ passed$ ]]; then
    echo "$suite: $result"
  elif [ -z "$commit" ]; then
    echo "$suite ran on an unrecorded commit, re-run it"
  elif [ "$commit" != "$head" ]; then
    echo "$suite last ran on ${commit:0:12}"
  elif [ "$tree" = "changed" ]; then
    echo "the commit or tree changed while $suite ran"
  elif [ "$tree" != "clean" ]; then
    echo "$suite ran on a dirty tree"
  fi
}

suite_line() {
  local suite="$1" result commit
  result="$(stamp_get "$suite" || true)"
  commit="$(stamp_get "${suite}_commit" || true)"
  if [ -n "$result" ] && [ -n "$commit" ]; then
    result="$result (${commit:0:12} $(stamp_get "${suite}_tree" || true))"
  fi
  printf '  %-9s %s\n' "$suite:" "${result:-not run}"
}

# Exits 0 only when both suites passed on HEAD with a clean tree.
show_status() {
  if [ ! -f "$STAMP" ]; then
    echo "verify: no stamp yet; run ./verify.sh"
    return 1
  fi

  local time commit head suite problem state="" valid=0
  time="$(stamp_get time || true)"
  commit="$(stamp_get commit || true)"
  head="$(head_commit)"

  for suite in editmode playmode; do
    problem="$(suite_problem "$suite" "$head")"
    if [ -n "$problem" ]; then
      state="${state:+$state; }$problem"
    fi
  done

  if [ -n "$(tree_changes)" ]; then
    state="${state:+$state; }the tree has uncommitted changes"
  fi

  if [ -z "$state" ]; then
    state="valid for HEAD"
  else
    state="NOT VALID for ${head:0:12} ($state)"
    valid=1
  fi

  printf 'last verify: %s\n' "${time:-unknown}"
  printf '  commit:   %s\n' "${commit:-unknown}"
  suite_line scene
  suite_line editmode
  suite_line playmode
  printf '  state:    %s\n' "$state"
  return "$valid"
}

# Puts a committed scene back when the build only renumbered it, so the suites
# run on the commit itself. Anything else stays exactly as it is.
settle_scene() {
  local name="$1" had_edits="$2" path
  path="$(scene_path "$name")"
  if git -C "$ROOT" diff --quiet HEAD -- "$path"; then
    return 0
  elif [ -n "$had_edits" ]; then
    echo "    $name.unity had uncommitted changes before the build: left as built"
  elif [ "$(head_commit)" != "$STEP_COMMIT" ]; then
    echo "    a commit landed during the build: $name.unity left as built"
  elif ! git -C "$ROOT" show "$STEP_COMMIT:$path" \
    | "$ROOT/Tools/scene-diff" - "$ROOT/$path" > "$LOGS/scene-$name.diff" 2>&1; then
    echo "    scene-diff found more than new ids, or failed: $name.unity left as built"
    echo "    (see Logs/verify/scene-$name.diff)"
  elif git -C "$ROOT" checkout -q -- "$path"; then
    echo "    only ids changed: put the committed $name.unity back"
  else
    echo "    could not put the committed $name.unity back: left as built"
  fi
}

# With "settle", a scene that only got new ids goes back to the committed one.
run_scene() {
  local settle="${1:-}" name path edited=" " before changed=""
  require_unity
  step_begin
  before="$LOGS/before.$(date +%Y%m%d-%H%M%S)"
  for name in $SCENES; do
    path="$(scene_path "$name")"
    if [ -n "$(git -C "$ROOT" status --porcelain -- "$path" 2>&1)" ]; then
      edited="$edited$name "
      if [ -f "$ROOT/$path" ]; then
        mkdir -p "$before"
        cp "$ROOT/$path" "$before/$name.unity"
      fi
    fi
  done

  echo "==> building the scenes"
  "$UNITY" -batchmode -quit -projectPath "$ROOT" \
    -executeMethod Unbounded.Editor.MainSceneBuilder.Build \
    -logFile "$LOGS/scene.log"

  for name in $SCENES; do
    path="$(scene_path "$name")"

    # The build overwrites the scenes, so keep whatever edits it did not repeat.
    if [ -f "$before/$name.unity" ]; then
      if "$ROOT/Tools/scene-diff" "$before/$name.unity" "$ROOT/$path" >/dev/null 2>&1; then
        rm -f "$before/$name.unity"
      else
        echo "    the build replaced uncommitted edits in $name.unity; they are kept in"
        echo "    Logs/verify/${before##*/}"
      fi
    fi

    if [ "$settle" = "settle" ]; then
      case "$edited" in
        *" $name "*) settle_scene "$name" edited ;;
        *) settle_scene "$name" "" ;;
      esac
    elif ! git -C "$ROOT" diff --quiet -- "$path"; then
      changed="$changed $path"
    fi
  done
  rmdir "$before" 2>/dev/null || true

  if [ -n "$changed" ]; then
    echo "    the scenes are generated: inspect with Tools/scene-diff, discard with"
    echo "    git checkout --$changed"
  fi
  echo "    ok (log: Logs/verify/scene.log)"
  stamp_result scene ok
}

run_tests() {
  local platform="$1"
  local xml="$LOGS/$platform.xml"
  local status=0
  local key
  key="$(printf '%s' "$platform" | tr '[:upper:]' '[:lower:]')"

  require_unity
  step_begin
  rm -f "$xml"
  echo "==> $platform tests"
  "$UNITY" -batchmode -projectPath "$ROOT" -runTests \
    -testPlatform "$platform" -testResults "$xml" \
    -logFile "$LOGS/$platform.log" || status=$?

  if [ ! -f "$xml" ]; then
    echo "    no results written -- see Logs/verify/$platform.log" >&2
    stamp_result "$key" "FAILED (no results)"
    return 1
  fi

  local total failed
  total="$(sed -n 's/.*<test-run[^>]* total="\([0-9]*\)".*/\1/p' "$xml" | head -n 1)"
  failed="$(sed -n 's/.*<test-run[^>]* failed="\([0-9]*\)".*/\1/p' "$xml" | head -n 1)"

  if [ "$status" -ne 0 ] || [ "${failed:-1}" -ne 0 ] || [ "${total:-0}" -eq 0 ]; then
    echo "    FAILED: ${failed:-?} of ${total:-?} (log: Logs/verify/$platform.log)" >&2
    stamp_result "$key" "FAILED ${failed:-?}/${total:-?}"
    return 1
  fi

  echo "    ok: ${total:-?} passed"
  stamp_result "$key" "${total:-?} passed"
}

run_capture() {
  local app="$ROOT/Builds/macOS/Unbounded.app/Contents/MacOS/Unbounded"
  local out="${CAPTURE_DIR:-$LOGS/capture}"
  local seconds="${CAPTURE_SECONDS:-60}"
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
    run_scene settle
    run_tests EditMode
    run_tests PlayMode
    show_status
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
