#!/usr/bin/env bash
# Builds the Lampa web bundle and copies it into the UWP project.
#
# The stock gulpfile has no one-shot build task: pack_github expects
# dest/app.js to exist already. We append a temporary build_uwp task to a
# copy of the gulpfile, run it, and remove the copy. Only ignored build output
# (dest/, build/) is written in the Lampa checkout.
#
# The UWP project itself still has to be built on Windows with Visual Studio.
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "${SCRIPT_DIR}/.." && pwd)"
LAMPA_REPO="${1:-$(cd "${REPO_ROOT}/../lampa-uwp" && pwd)}"
DEST="${REPO_ROOT}/src/LampaXbox/Web/lampa"
TMP_GULPFILE="${LAMPA_REPO}/gulpfile.uwp.js"

cleanup() {
  rm -f "${TMP_GULPFILE}"
}
trap cleanup EXIT

echo "Lampa repo : ${LAMPA_REPO}"
echo "Destination: ${DEST}"

cd "${LAMPA_REPO}"

if [[ ! -d node_modules ]]; then
  echo "Installing npm dependencies..."
  npm install
fi

rm -rf build/github/lampa
rm -f dest/app.js

cat gulpfile.js > "${TMP_GULPFILE}"
cat >> "${TMP_GULPFILE}" <<'EOF'

function wait_for_app(done) {
    const started = Date.now();
    const timer = setInterval(() => {
        if (fs.existsSync(dstFolder + 'app.js') && fs.statSync(dstFolder + 'app.js').size > 0) {
            clearInterval(timer);
            done();
        } else if (Date.now() - started > 120000) {
            clearInterval(timer);
            done(new Error('Timed out waiting for dest/app.js'));
        }
    }, 100);
}
exports.build_uwp = series(merge, wait_for_app, sass_task, lang_task, sync_github, uglify_task, public_github, write_manifest, index_github);
EOF

echo "Building Lampa (gulp build_uwp)..."
npx gulp --gulpfile gulpfile.uwp.js build_uwp

if [[ ! -f build/github/lampa/index.html ]]; then
  echo "Build output not found: build/github/lampa/index.html" >&2
  exit 1
fi

rm -rf "${DEST}"
mkdir -p "${DEST}"

if command -v rsync >/dev/null 2>&1; then
  rsync -a build/github/lampa/ "${DEST}/"
else
  cp -a build/github/lampa/. "${DEST}/"
fi

# Keep the folder in git even though generated assets are ignored.
touch "${DEST}/.gitkeep"

echo "Done. Lampa assets copied to ${DEST}"
