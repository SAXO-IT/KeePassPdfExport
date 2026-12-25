// Copyright (C) 2026 Stefan Hartung
// SPDX-License-Identifier: GPL-3.0-or-later

using KeePass.App;
using KeePass.Util;
using KeePassLib;

namespace KeePassPdfExport
{
    internal static class PolicyGuard
    {
        /// <summary>
        /// Ein PDF ist Ausdruck und Dateiexport zugleich, deshalb müssen beide KeePass-Richtlinien
        /// den Vorgang erlauben. Verlangt die Druckrichtlinie den Hauptschlüssel, wird er abgefragt.
        /// </summary>
        public static bool AllowPdfExport(PwDatabase database, bool confirmMasterKey)
        {
            if (!AppPolicy.Try(AppPolicyId.Export)) return false;
            if (!AppPolicy.Try(AppPolicyId.Print)) return false;
            if (!confirmMasterKey && AppPolicy.Current.PrintNoKey) return true;
            return KeyUtil.ReAskKey(database, true);
        }
    }
}
