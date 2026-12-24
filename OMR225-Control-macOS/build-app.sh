#!/bin/bash
set -euo pipefail

fail() {
    printf 'OMR225 build: %s\n' "$*" >&2
    exit 1
}

[[ $(uname -s) == Darwin ]] || fail 'Run this script on macOS.'
[[ $(uname -m) == arm64 ]] || fail 'Use a native arm64 Terminal session on an Apple Silicon Mac.'

root=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd -P)
dist="$root/dist"
app="$dist/OMR225 Control.app"
lock="$dist/.publish.lock"
stage=''
backup_dir=''
backup_app=''

[[ ! -L "$dist" ]] || fail "Output directory is a symbolic link: $dist"
mkdir -p -- "$dist"
mkdir -- "$lock" || fail "Another build is using $dist. Check $lock."

cleanup() {
    local status=$?
    if [[ -n "$backup_app" && -d "$backup_app" && ! -e "$app" && ! -L "$app" ]]; then
        mv -- "$backup_app" "$app" || printf 'Previous build remains at %s\n' "$backup_app" >&2
    fi
    if [[ -n "$backup_dir" ]]; then
        rmdir -- "$backup_dir" 2>/dev/null || true
    fi
    if [[ -n "$stage" ]] && ! rmdir -- "$stage" 2>/dev/null; then
        printf 'Staged build remains at %s\n' "$stage" >&2
    fi
    rmdir -- "$lock" 2>/dev/null || true
    return "$status"
}
trap cleanup EXIT
trap 'exit 130' INT
trap 'exit 143' TERM

cd -- "$root"
swift=$(/usr/bin/xcrun --find swift) || fail 'Install Xcode Command Line Tools with xcode-select --install.'
/usr/bin/plutil -lint "$root/Info.plist"
"$swift" build -c release --arch arm64 --product Omr225Mac
bin_dir=$("$swift" build -c release --arch arm64 --show-bin-path)
binary="$bin_dir/Omr225Mac"
[[ -x "$binary" ]] || fail "Compiled executable is missing: $binary"
[[ $(/usr/bin/xcrun lipo -archs "$binary") == arm64 ]] || fail 'The compiled executable is not arm64.'

locale_files=( "$root"/Sources/Omr225Mac/Resources/*.tsv )
[[ -f "${locale_files[0]}" ]] || fail 'Locale catalogs are missing from Sources/Omr225Mac/Resources.'

# Package and verify the entire bundle before replacing an existing build.
stage=$(mktemp -d "$dist/.omr225-stage.XXXXXXXX")
staged_app="$stage/OMR225 Control.app"
contents="$staged_app/Contents"
mkdir -p -- "$contents/MacOS" "$contents/Resources/Locales"
/usr/bin/install -m 0755 "$binary" "$contents/MacOS/Omr225Mac"
/usr/bin/install -m 0644 "$root/Info.plist" "$contents/Info.plist"
/usr/bin/install -m 0644 "$root/Omr225.icns" "$contents/Resources/Omr225.icns"
for catalog in "${locale_files[@]}"; do
    /usr/bin/install -m 0644 "$catalog" "$contents/Resources/Locales/${catalog##*/}"
done

/usr/bin/codesign --force --sign - "$staged_app"
/usr/bin/codesign --verify --strict --verbose=2 "$staged_app"

if [[ -e "$app" || -L "$app" ]]; then
    [[ -d "$app" && ! -L "$app" ]] || fail "Expected a regular app bundle at $app"
    backup_dir=$(mktemp -d "$dist/.omr225-previous.XXXXXXXX")
    backup_app="$backup_dir/OMR225 Control.app"
    mv -- "$app" "$backup_app"
fi
mv -- "$staged_app" "$app"

printf 'Built %s\n' "$app"
if [[ -n "$backup_app" ]]; then
    printf 'Previous build saved at %s\n' "$backup_app"
fi
