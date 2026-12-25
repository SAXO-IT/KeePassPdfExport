#!/bin/sh
# Baut die Linux-Variante mit Mono (mcs).
#
#   ./build-linux.sh [--test] [KeePass-Verzeichnis]
#
# Ergebnis: dist/linux/KeePassPdfExport/ und dist/linux/install.sh
# Die NuGet-Pakete werden heruntergeladen und gegen feste Prüfsummen geprüft. Für
# Builds ohne Netz lässt sich mit NUPKG_DIR ein Ordner mit den Paketen angeben.
set -eu
export LC_ALL=C.UTF-8

root=$(cd "$(dirname "$0")" && pwd)
run_tests=0
if [ "${1:-}" = "--test" ]; then run_tests=1; shift; fi

keepass_dir=${1:-}
if [ -z "$keepass_dir" ]; then
    for dir in /usr/lib/keepass /usr/lib/keepass2 /usr/share/keepass; do
        if [ -f "$dir/KeePass.exe" ]; then keepass_dir=$dir; break; fi
    done
fi
if [ ! -f "$keepass_dir/KeePass.exe" ]; then
    echo "KeePass.exe nicht gefunden. Bitte das KeePass-Verzeichnis angeben." >&2
    exit 1
fi
for tool in mcs mono unzip sha256sum; do
    command -v "$tool" >/dev/null || {
        echo "'$tool' fehlt. Fedora/AlmaLinux: sudo dnf install mono-devel mono-winforms unzip" >&2
        exit 1
    }
done

work="$root/artifacts/linux"
dist="$root/dist/linux/KeePassPdfExport"
packages=${NUPKG_DIR:-$work/nupkg}
rm -rf "$root/dist/linux"
mkdir -p "$work" "$packages" "$dist"

# Paket, Version, SHA-256, DLLs im Paket
fetch() {
    file="$packages/$1.$2.nupkg"
    if [ ! -f "$file" ]; then
        curl -fsSL -o "$file" "https://api.nuget.org/v3-flatcontainer/$1/$2/$1.$2.nupkg"
    fi
    echo "$3  $file" | sha256sum -c --quiet -
    shift 3
    unzip -qojd "$dist" "$file" "$@"
}
fetch pdfsharp 6.2.4 5647882339b327cbf6da9ea3f882efb335f8d602e6fd45323adf9e78da53cf67 \
    lib/netstandard2.0/PdfSharp.dll lib/netstandard2.0/PdfSharp.System.dll lib/netstandard2.0/PdfSharp.Shared.dll
fetch qrcoder 1.6.0 d84bffe9decf1fa2b8755610407959f998209029c3b6b95a1b282ceb9983a36f \
    lib/net40/QRCoder.dll
fetch microsoft.extensions.logging.abstractions 8.0.3 e4c498d5a13051b4577a148f1d8c3470167215c507e2392069b75dc61322bb74 \
    lib/net462/Microsoft.Extensions.Logging.Abstractions.dll
fetch microsoft.extensions.dependencyinjection.abstractions 8.0.2 51f2df1100245f10da54f0bb7e813f277155117777d4fbbab902214e27372606 \
    lib/net462/Microsoft.Extensions.DependencyInjection.Abstractions.dll
fetch system.memory 4.5.5 10f43da352a29fb2b3188e4edd4dcf5100194c8b526e4f61fe2e2b5623775a22 \
    lib/net461/System.Memory.dll
fetch system.buffers 4.5.1 c30b3dd2c7e2f4cee4b823d692fd42118309b42ab1f5007f923d329a5b0d6b12 \
    lib/net461/System.Buffers.dll
fetch system.numerics.vectors 4.5.0 a9d49320581fda1b4f4be6212c68c01a22cdf228026099c20a8eabefcf90f9cf \
    lib/net46/System.Numerics.Vectors.dll
fetch system.runtime.compilerservices.unsafe 4.5.3 96764c52a44ee1161151e48ef07489f72047a851cb55b99e9f01d6908536d1a9 \
    lib/net461/System.Runtime.CompilerServices.Unsafe.dll
chmod 644 "$dist"/*.dll

netstandard=
for file in /usr/lib/mono/4.5/Facades/netstandard.dll /usr/lib64/mono/4.5/Facades/netstandard.dll; do
    if [ -f "$file" ]; then netstandard=$file; break; fi
done
if [ -z "$netstandard" ]; then
    echo "netstandard.dll von Mono nicht gefunden (Paket mono-core bzw. mono-devel)." >&2
    exit 1
fi

src="$root/src/KeePassPdfExport"
compile() {
    mcs -nologo -langversion:7.2 -optimize+ -debug- -define:LINUX \
        -r:"$dist/PdfSharp.dll" -r:"$dist/PdfSharp.System.dll" -r:"$dist/PdfSharp.Shared.dll" \
        -r:"$dist/QRCoder.dll" -r:"$netstandard" \
        -r:System.dll -r:System.Core.dll -r:System.Drawing.dll -r:System.Windows.Forms.dll \
        -r:System.Web.Extensions.dll "$@"
}

echo "Baue gegen $keepass_dir/KeePass.exe"
compile -warnaserror+ -target:library -out:"$dist/KeePassPdfExport.dll" -r:"$keepass_dir/KeePass.exe" \
    "$src"/*.cs "$root/packaging/linux/AssemblyInfo.cs"
cp "$root/LICENSE.txt" "$root/NOTICE.txt" "$dist/"
mkdir "$dist/licenses"
for file in "$root"/licenses/*.txt; do
    # WebView2 gehört nur zur Windows-Variante.
    case "$file" in */WebView2*) ;; *) cp "$file" "$dist/licenses/" ;; esac
done
cp "$root/packaging/linux/install.sh" "$root/README.md" "$root/dist/linux/"

if [ "$run_tests" = 1 ]; then
    tests="$work/tests"
    mkdir -p "$tests"
    cp "$keepass_dir/KeePass.exe" "$dist"/*.dll "$tests/"
    rm -f "$tests/KeePassPdfExport.dll"
    compile -target:exe -out:"$tests/KeePassPdfExport.Tests.exe" -r:"$tests/KeePass.exe" \
        "$src"/*.cs "$root"/tests/KeePassPdfExport.Tests/*.cs
    mono "$tests/KeePassPdfExport.Tests.exe"
fi

echo "Fertig: $dist"
