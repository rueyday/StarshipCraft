#!/bin/bash
# Play the web build locally: Tools/web/serve.sh [folder] [port]
# (a browser won't load it from a file:// path)
cd "$(dirname "$0")/../.." || exit 1
DIR=${1:-builds/webgl} PORT=${2:-8080}
[ -f "$DIR/index.html" ] || { echo "No web build in $DIR yet: run Build → WebGL in Unity first."; exit 1; }
echo "http://localhost:$PORT"
exec python3 -m http.server "$PORT" --bind 127.0.0.1 --directory "$DIR"
