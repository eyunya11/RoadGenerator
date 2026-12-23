#!/usr/bin/env bash
# Unity用パッケージの .meta に、付け忘れや余りがないかを調べる。
set -euo pipefail
cd "$(dirname "$0")/.."

package="Packages/com.eyunya11.roadgenerator"
test -d "$package"

status=0
while IFS= read -r -d '' path; do
  case "$path" in
    *.meta)
      [ -e "${path%.meta}" ] || { echo "元のファイルがない: $path"; status=1; } ;;
    *)
      [ -e "$path.meta" ] || { echo ".metaがない: $path"; status=1; } ;;
  esac
done < <(find "$package" -mindepth 1 \( -name '.*' -o -name '*~' \) -prune -o -print0)
exit "$status"
