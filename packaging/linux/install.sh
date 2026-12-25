#!/bin/sh
# Installiert KeePassPdfExport in ein vorhandenes KeePass 2.x unter Linux (Mono).
#
#   sudo ./install.sh [KeePass-Verzeichnis]
#   sudo ./install.sh --uninstall [KeePass-Verzeichnis]
#
# Unter Fedora und AlmaLinux ist das RPM-Paket der bessere Weg.
set -eu

here=$(cd "$(dirname "$0")" && pwd)
uninstall=0
if [ "${1:-}" = "--uninstall" ]; then uninstall=1; shift; fi

keepass_dir=${1:-}
if [ -z "$keepass_dir" ]; then
    # Fedora/AlmaLinux, Debian/Ubuntu, Arch
    for dir in /usr/lib/keepass /usr/lib/keepass2 /usr/share/keepass; do
        if [ -f "$dir/KeePass.exe" ]; then keepass_dir=$dir; break; fi
    done
fi
if [ -z "$keepass_dir" ] || [ ! -f "$keepass_dir/KeePass.exe" ]; then
    echo "KeePass.exe nicht gefunden. Bitte das KeePass-Verzeichnis angeben." >&2
    exit 1
fi

target="$keepass_dir/Plugins/KeePassPdfExport"
if [ "$uninstall" = 1 ]; then
    if [ -d "$target" ]; then rm -r -- "$target"; fi
    echo "Entfernt: $target"
    exit 0
fi

if [ -d "$target" ]; then rm -r -- "$target"; fi
mkdir -p "$target"
cp -R "$here"/KeePassPdfExport/. "$target/"
chmod 755 "$keepass_dir/Plugins"
find "$target" -type d -exec chmod 755 {} +
find "$target" -type f -exec chmod 644 {} +
echo "Installiert: $target"

if command -v fc-match >/dev/null; then
    case "$(fc-match -f '%{file}' 'Arial:fontformat=TrueType')" in
        *.ttf) ;;
        *) echo "Hinweis: Bitte die Liberation-Schriften installieren (Fedora: liberation-sans-fonts, Debian: fonts-liberation)." ;;
    esac
fi
echo "Bitte KeePass neu starten."
