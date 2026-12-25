%global plugin      KeePassPdfExport
%global keepass_dir %{_prefix}/lib/keepass
%global plugin_dir  %{keepass_dir}/Plugins
# Die DLL läuft nur ab der KeePass-Version, gegen die sie gebaut wurde.
%global keepass_ver %(rpm -q --qf '%%{VERSION}' keepass 2>/dev/null | grep -E '^[0-9.]+$' || echo 2.57.1)
%global nuget       https://api.nuget.org/v3-flatcontainer
%global debug_package %{nil}
# Mitgelieferte .NET-Bibliotheken sind privat und sollen keine Paketbeziehungen erzeugen.
%global __provides_exclude_from ^%{plugin_dir}/.*$
%global __requires_exclude_from ^%{plugin_dir}/.*$

Name:           keepass-pdfexport
Version:        1.0.0
Release:        1%{?dist}
Summary:        PDF export plugin for KeePass
Summary(de):    PDF-Export-Plugin für KeePass

# Plugin: GPL-3.0-or-later; PDFsharp, QRCoder, .NET: MIT; BigGustave in PDFsharp: Unlicense
License:        GPL-3.0-or-later AND MIT AND Unlicense
URL:            https://github.com/SAXO-IT/%{plugin}
Source0:        %{url}/archive/v%{version}/%{plugin}-%{version}.tar.gz
Source1:        %{nuget}/pdfsharp/6.2.4/pdfsharp.6.2.4.nupkg
Source2:        %{nuget}/qrcoder/1.6.0/qrcoder.1.6.0.nupkg
Source3:        %{nuget}/microsoft.extensions.logging.abstractions/8.0.3/microsoft.extensions.logging.abstractions.8.0.3.nupkg
Source4:        %{nuget}/microsoft.extensions.dependencyinjection.abstractions/8.0.2/microsoft.extensions.dependencyinjection.abstractions.8.0.2.nupkg
Source5:        %{nuget}/system.memory/4.5.5/system.memory.4.5.5.nupkg
Source6:        %{nuget}/system.buffers/4.5.1/system.buffers.4.5.1.nupkg
Source7:        %{nuget}/system.numerics.vectors/4.5.0/system.numerics.vectors.4.5.0.nupkg
Source8:        %{nuget}/system.runtime.compilerservices.unsafe/4.5.3/system.runtime.compilerservices.unsafe.4.5.3.nupkg

BuildArch:      noarch
BuildRequires:  keepass >= 2.57.1
BuildRequires:  mono-devel
BuildRequires:  mono-winforms
BuildRequires:  mono(System.Web.Extensions) = 4.0.0.0
BuildRequires:  unzip
BuildRequires:  fontconfig
BuildRequires:  liberation-sans-fonts
BuildRequires:  liberation-mono-fonts

Requires:       keepass >= %{keepass_ver}
Requires:       mono(System.Web.Extensions) = 4.0.0.0
Requires:       fontconfig
Requires:       liberation-sans-fonts
Requires:       liberation-mono-fonts
Recommends:     xdg-utils

%description
KeePassPdfExport exports KeePass entries and groups to PDF, including TOTP
activation QR codes, header, footer, logo, watermark, page numbers and optional
AES password protection. The user interface is in German.

%description -l de
KeePassPdfExport exportiert KeePass-Einträge und -Gruppen als PDF: mit
TOTP-Aktivierungs-QR-Codes, Kopf- und Fußzeile, Logo, Wasserzeichen,
Seitenzahlen und optionalem AES-Kennwortschutz.

%prep
%autosetup -n %{plugin}-%{version}

%build
NUPKG_DIR=%{_sourcedir} sh ./build-linux.sh --test %{keepass_dir}

%install
install -d %{buildroot}%{plugin_dir}/%{plugin}
install -p -m 0644 dist/linux/%{plugin}/*.dll %{buildroot}%{plugin_dir}/%{plugin}/

%files
%license LICENSE.txt NOTICE.txt dist/linux/%{plugin}/licenses
%doc README.md CHANGELOG.md
# Das KeePass-Paket legt das Verzeichnis Plugins nicht an.
%dir %{plugin_dir}
%{plugin_dir}/%{plugin}

%changelog
* Fri Dec 25 2026 Stefan Hartung - 1.0.0-1
- Erste Veröffentlichung
