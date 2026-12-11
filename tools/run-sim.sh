#!/usr/bin/env bash
# Play-simulation harness: build (if needed) and run the Linux sim
# player under Xvfb with Mesa software GL, drive the scripted tour,
# and verify the screenshots. See Assets/_Project/Scripts/Sim/SimDriver.cs.
#
# Usage: tools/run-sim.sh [--build]
#   --build   rebuild the Linux player first (needs a valid Unity
#             licence; run `unity license activate --personal
#             --accept-eula` if it lapsed)
# Output: ~/workspace/bcf-sim/shots/*.png + sim-results.txt
set -u

SIM_DIR="$HOME/workspace/bcf-sim"
SHOTS="$SIM_DIR/shots"
PLAYER="$SIM_DIR/BillionCansFactorySim.x86_64"
BUILD_COPY="$HOME/workspace/bcf-local"
UNITY="$HOME/Unity/Hub/Editor/6000.3.30f1/Editor/Unity"
mkdir -p "$SHOTS"

if [ "${1:-}" = "--build" ] || [ ! -x "$PLAYER" ]; then
  echo "[run-sim] building Linux sim player..."
  rsync -a "$HOME/workspace/billion-cans-factory/Assets/" "$BUILD_COPY/Assets/"
  pgrep -f localproxy.py >/dev/null || \
    setsid nohup python3 "$HOME/workspace/tools/localproxy.py" \
      >/tmp/localproxy.log 2>&1 &
  (
    cd "$BUILD_COPY" || exit 1
    unset http_proxy https_proxy HTTP_PROXY HTTPS_PROXY ALL_PROXY all_proxy
    export LD_PRELOAD="$HOME/workspace/tools/nochown.so"
    export JAVA_TOOL_OPTIONS="-Dhttp.proxyHost=127.0.0.1 -Dhttp.proxyPort=18080 -Dhttps.proxyHost=127.0.0.1 -Dhttps.proxyPort=18080 -Djava.net.useSystemProxies=false"
    export BCF_SIM_OUT="$PLAYER"
    timeout 900 "$UNITY" -batchmode -nographics -quit \
      -projectPath "$PWD" -buildTarget StandaloneLinux64 \
      -executeMethod BillionCansFactory.Editor.SimBuild.BuildLinux \
      -logFile "$HOME/workspace/bcf-sim-build.log"
  )
  if [ ! -x "$PLAYER" ]; then
    echo "[run-sim] BUILD FAILED — see ~/workspace/bcf-sim-build.log"
    grep -E "No valid Unity|error CS|SIMBUILD" \
      "$HOME/workspace/bcf-sim-build.log" | head -5
    exit 1
  fi
fi

# Fresh profile so the tour always starts a new game and never
# touches a real save/PlayerPrefs.
PROFILE="$(mktemp -d /tmp/bcf-sim-home.XXXXXX)"
rm -f "$SHOTS"/*.png "$SHOTS/sim-results.txt"
echo "[run-sim] running tour (Xvfb + software GL, fresh profile $PROFILE)..."
HOME="$PROFILE" LIBGL_ALWAYS_SOFTWARE=1 vblank_mode=0 \
  timeout 600 xvfb-run -a -s "-screen 0 1280x720x24" \
  "$PLAYER" -bcf-sim -bcf-sim-out "$SHOTS" \
  -screen-width 1280 -screen-height 720 -screen-fullscreen 0 \
  -logFile "$SIM_DIR/player.log"
code=$?
echo "[run-sim] player exit code: $code"
grep "\[SIM\]" "$SIM_DIR/player.log" | tail -40

python3 - "$SHOTS" <<'PYEOF'
import os, sys
from PIL import Image
shots = sys.argv[1]
bad = 0
for name in sorted(os.listdir(shots)):
    if not name.endswith(".png"):
        continue
    path = os.path.join(shots, name)
    im = Image.open(path).convert("RGB")
    px = list(im.resize((64, 36)).getdata())
    n = len(px)
    mean = tuple(sum(c[i] for c in px) / n for i in range(3))
    var = sum(sum((c[i] - mean[i]) ** 2 for i in range(3)) for c in px) / n
    magenta = sum(1 for c in px if c[0] > 200 and c[1] < 80 and c[2] > 200) / n
    flag = ""
    if var < 50: flag += " BLANK?"
    if magenta > 0.05: flag += f" MAGENTA {magenta:.0%}"
    if flag: bad += 1
    print(f"{name}: {im.size[0]}x{im.size[1]} {os.path.getsize(path)}B "
          f"mean={tuple(round(m) for m in mean)} var={var:.0f}{flag}")
sys.exit(1 if bad else 0)
PYEOF
shot_code=$?
[ "$code" -eq 0 ] && [ "$shot_code" -eq 0 ] && echo "[run-sim] OK" || echo "[run-sim] FAILURES above"
exit $(( code != 0 || shot_code != 0 ))
