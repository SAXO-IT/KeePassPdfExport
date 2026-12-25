// Copyright (C) 2026 Stefan Hartung
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using QRCoder;

namespace KeePassPdfExport
{
    /// <summary>TOTP-Aktivierungsdaten eines Eintrags samt QR-Matrix.</summary>
    internal sealed class OtpActivation
    {
        private readonly bool _native;
        private readonly bool _otpField;

        public OtpActivation(string uri, string key, bool[][] modules, bool native, bool otpField)
        {
            Uri = uri;
            Key = key;
            Modules = modules;
            _native = native;
            _otpField = otpField;
        }

        public string Uri { get; private set; }

        /// <summary>Derselbe Schlüssel wie im QR-Code, als Base32.</summary>
        public string Key { get; private set; }

        /// <summary>Quadratische Matrix [Zeile][Spalte] einschließlich Ruhezone; true = schwarz.</summary>
        public bool[][] Modules { get; private set; }

        /// <summary>Felder, deren Inhalt vollständig im QR-Code steckt, müssen nicht noch einmal gedruckt werden.</summary>
        public bool UsesField(string name)
        {
            if (_otpField && string.Equals(name, "otp", StringComparison.OrdinalIgnoreCase)) return true;
            return _native && name != null && name.StartsWith("TimeOtp-", StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>
    /// Erkennt TOTP-Daten in den nativen KeePass-Feldern (TimeOtp-*) und im Feld "otp"
    /// (otpauth-URI, KeeOtp-Format oder reiner Base32-Schlüssel). Was sich nicht als TOTP
    /// übertragen lässt (HOTP, Steam, unbekannter Algorithmus, ungültige Werte), ergibt
    /// null; die Felder erscheinen dann unverändert im PDF statt eines falschen QR-Codes.
    /// </summary>
    internal static class OtpReader
    {
        private sealed class Totp
        {
            public byte[] Secret;
            public string Algorithm = "SHA1";
            public int Digits = 6;
            public int Period = 30;
            public string Issuer;
            public string OriginalUri;
        }

        public static OtpActivation TryRead(Func<string, string> readField, string title, string userName)
        {
            if (readField == null) throw new ArgumentNullException("readField");

            Totp native = Guard(() => ReadNative(readField));
            Totp field = Guard(() => ReadOtpField(FirstNonBlank(readField("otp"), readField("OTP"), readField("Otp"))));

            // KeePass selbst erzeugt Codes nur aus TimeOtp-*. Diese Felder haben daher Vorrang.
            Totp totp = native ?? field;
            if (totp == null) return null;

            bool otpFieldCovered = field != null && SameParameters(totp, field);
            string key = EncodeBase32(totp.Secret);

            // Eine vorhandene URI bleibt samt Konto und Aussteller erhalten, sofern der Schlüssel
            // darin ohne Leerzeichen o. Ä. steht, an denen Authenticator-Apps scheitern.
            string uri = otpFieldCovered ? field.OriginalUri : null;
            if (uri == null || uri.IndexOf(key, StringComparison.OrdinalIgnoreCase) < 0)
            {
                if (otpFieldCovered && totp.Issuer == null) totp.Issuer = field.Issuer;
                uri = BuildUri(totp, title, userName);
            }

            try
            {
                return new OtpActivation(uri, key, CreateMatrix(uri), native != null, otpFieldCovered);
            }
            catch (QRCoder.Exceptions.DataTooLongException)
            {
                return null;
            }
        }

        private static Totp Guard(Func<Totp> read)
        {
            try { return read(); }
            catch (FormatException) { return null; }
        }

        private static bool SameParameters(Totp a, Totp b)
        {
            return a == b || (EncodeBase32(a.Secret) == EncodeBase32(b.Secret) &&
                a.Algorithm == b.Algorithm && a.Digits == b.Digits && a.Period == b.Period);
        }

        private static Totp ReadNative(Func<string, string> readField)
        {
            // Reihenfolge wie in KeePass.
            byte[] secret = null;
            string value = readField("TimeOtp-Secret");
            if (!string.IsNullOrEmpty(value)) secret = new UTF8Encoding(false).GetBytes(value);
            else if (!string.IsNullOrWhiteSpace(value = readField("TimeOtp-Secret-Hex"))) secret = DecodeHex(value);
            else if (!string.IsNullOrWhiteSpace(value = readField("TimeOtp-Secret-Base32"))) secret = DecodeBase32(value);
            else if (!string.IsNullOrWhiteSpace(value = readField("TimeOtp-Secret-Base64"))) secret = DecodeBase64(value);
            if (secret == null) return null;

            return new Totp
            {
                Secret = RequireSecret(secret),
                Algorithm = ParseAlgorithm(readField("TimeOtp-Algorithm")),
                Digits = ParseNumber(readField("TimeOtp-Length"), 6, 8),
                Period = ParseNumber(readField("TimeOtp-Period"), 30, 86400)
            };
        }

        private static Totp ReadOtpField(string otp)
        {
            string value = (otp ?? string.Empty).Trim();
            if (value.Length == 0) return null;

            const string scheme = "otpauth://";
            string originalUri = null;
            string query = value;
            if (value.StartsWith(scheme, StringComparison.OrdinalIgnoreCase))
            {
                int typeEnd = value.IndexOfAny(new char[] { '/', '?' }, scheme.Length);
                string type = (typeEnd < 0) ? value.Substring(scheme.Length)
                    : value.Substring(scheme.Length, typeEnd - scheme.Length);
                RequireTotp(type);
                int question = value.IndexOf('?');
                if (question < 0) throw new FormatException("otpauth-URI ohne Parameter.");
                query = value.Substring(question + 1);
                int fragment = query.IndexOf('#');
                if (fragment >= 0) query = query.Substring(0, fragment);
                originalUri = value;
            }

            Dictionary<string, string> parameters = ParseQuery(query);
            string secret = Get(parameters, "secret");
            if (secret == null && originalUri == null) secret = Get(parameters, "key");
            if (secret == null)
            {
                if (originalUri != null || value.IndexOf('=') >= 0 && value.TrimEnd('=').IndexOf('=') >= 0)
                    throw new FormatException("Kein OTP-Schlüssel enthalten.");
                // Manche Datenbanken speichern im Feld "otp" nur den Base32-Schlüssel.
                byte[] raw = DecodeBase32(value);
                if (raw.Length < 5) throw new FormatException("Kein OTP-Schlüssel.");
                return new Totp { Secret = raw };
            }

            RequireTotp(Get(parameters, "type"));
            RequireTotp(Get(parameters, "encoder"));

            return new Totp
            {
                Secret = RequireSecret(DecodeSecret(secret, Get(parameters, "encoding"))),
                Algorithm = ParseAlgorithm(Get(parameters, "algorithm") ?? Get(parameters, "otpHashMode")),
                Digits = ParseNumber(Get(parameters, "digits") ?? Get(parameters, "size"), 6, 8),
                Period = ParseNumber(Get(parameters, "period") ?? Get(parameters, "step"), 30, 86400),
                Issuer = Get(parameters, "issuer"),
                OriginalUri = originalUri
            };
        }

        private static void RequireTotp(string type)
        {
            if (type != null && !string.Equals(type.Trim(), "totp", StringComparison.OrdinalIgnoreCase))
                throw new FormatException("OTP-Typ '" + type + "' wird nicht unterstützt.");
        }

        private static byte[] RequireSecret(byte[] secret)
        {
            if (secret.Length == 0) throw new FormatException("Der OTP-Schlüssel ist leer.");
            return secret;
        }

        private static byte[] DecodeSecret(string secret, string encoding)
        {
            switch ((encoding ?? "Base32").Trim().ToUpperInvariant())
            {
                case "BASE32": return DecodeBase32(secret);
                case "HEX": return DecodeHex(secret);
                case "BASE64": return DecodeBase64(secret);
                case "UTF8":
                case "UTF-8": return new UTF8Encoding(false).GetBytes(secret);
                default: throw new FormatException("Unbekannte Kodierung des OTP-Schlüssels.");
            }
        }

        private static string ParseAlgorithm(string value)
        {
            string s = (value ?? string.Empty).Trim().ToUpperInvariant()
                .Replace("HMAC", string.Empty).Replace("-", string.Empty).Replace("_", string.Empty);
            if (s.Length == 0 || s == "SHA1") return "SHA1";
            if (s == "SHA256" || s == "SHA512") return s;
            throw new FormatException("Unbekannter OTP-Algorithmus.");
        }

        private static int ParseNumber(string value, int fallback, int max)
        {
            if (string.IsNullOrWhiteSpace(value)) return fallback;
            int number;
            if (!int.TryParse(value.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out number) || number > max)
                throw new FormatException("Ungültiger OTP-Parameter.");
            return (number == 0) ? fallback : number; // 0 bedeutet in KeePass "Standard"
        }

        private static string BuildUri(Totp totp, string title, string userName)
        {
            string issuer = FirstNonBlank(totp.Issuer, title) ?? "KeePass";
            string account = FirstNonBlank(userName, title) ?? "Konto";
            return "otpauth://totp/" + Escape(issuer) + ":" + Escape(account) +
                "?secret=" + EncodeBase32(totp.Secret) +
                "&issuer=" + Escape(issuer) +
                "&algorithm=" + totp.Algorithm +
                "&digits=" + totp.Digits.ToString(CultureInfo.InvariantCulture) +
                "&period=" + totp.Period.ToString(CultureInfo.InvariantCulture);
        }

        private static string Escape(string value)
        {
            return System.Uri.EscapeDataString(value.Trim());
        }

        private static bool[][] CreateMatrix(string text)
        {
            using (QRCodeGenerator generator = new QRCodeGenerator())
            using (QRCodeData data = generator.CreateQrCode(text, QRCodeGenerator.ECCLevel.M))
            {
                bool[][] rows = new bool[data.ModuleMatrix.Count][];
                for (int y = 0; y < rows.Length; ++y)
                {
                    BitArray source = data.ModuleMatrix[y];
                    rows[y] = new bool[source.Count];
                    source.CopyTo(rows[y], 0);
                }
                return rows;
            }
        }

        private static Dictionary<string, string> ParseQuery(string query)
        {
            Dictionary<string, string> result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string part in query.TrimStart('?').Split('&'))
            {
                int equals = part.IndexOf('=');
                if (equals <= 0) continue;
                string key = System.Uri.UnescapeDataString(part.Substring(0, equals)).Trim();
                string value = part.Substring(equals + 1);
                // "+" steht im Aussteller für ein Leerzeichen, im Base64-Schlüssel dagegen für sich selbst.
                if (key.Equals("issuer", StringComparison.OrdinalIgnoreCase)) value = value.Replace('+', ' ');
                if (key.Length > 0) result[key] = System.Uri.UnescapeDataString(value).Trim();
            }
            return result;
        }

        private static string Get(Dictionary<string, string> values, string key)
        {
            string value;
            return values.TryGetValue(key, out value) && !string.IsNullOrWhiteSpace(value) ? value : null;
        }

        private static string FirstNonBlank(params string[] values)
        {
            foreach (string value in values)
                if (!string.IsNullOrWhiteSpace(value)) return value;
            return null;
        }

        private static string Compact(string value)
        {
            StringBuilder sb = new StringBuilder(value.Length);
            foreach (char c in value)
                if (!char.IsWhiteSpace(c) && c != '-') sb.Append(c);
            return sb.ToString();
        }

        private static byte[] DecodeBase64(string value)
        {
            return Convert.FromBase64String(value);
        }

        private static byte[] DecodeHex(string value)
        {
            string hex = Compact(value);
            if ((hex.Length % 2) != 0) throw new FormatException("Ungerade Hex-Länge.");
            byte[] bytes = new byte[hex.Length / 2];
            for (int i = 0; i < bytes.Length; ++i)
            {
                byte b;
                if (!byte.TryParse(hex.Substring(i * 2, 2), NumberStyles.AllowHexSpecifier,
                    CultureInfo.InvariantCulture, out b)) throw new FormatException("Kein Hex-Wert.");
                bytes[i] = b;
            }
            return bytes;
        }

        private const string Base32Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

        private static byte[] DecodeBase32(string value)
        {
            string s = Compact(value).TrimEnd('=').ToUpperInvariant();
            List<byte> result = new List<byte>(s.Length * 5 / 8);
            int buffer = 0;
            int bits = 0;
            foreach (char c in s)
            {
                int index = Base32Alphabet.IndexOf(c);
                if (index < 0) throw new FormatException("Kein Base32-Wert.");
                buffer = ((buffer << 5) | index) & 0xFFF;
                bits += 5;
                if (bits < 8) continue;
                bits -= 8;
                result.Add((byte)((buffer >> bits) & 0xFF));
            }
            return result.ToArray();
        }

        private static string EncodeBase32(byte[] data)
        {
            StringBuilder result = new StringBuilder((data.Length * 8 + 4) / 5);
            int buffer = 0;
            int bits = 0;
            foreach (byte b in data)
            {
                buffer = ((buffer << 8) | b) & 0xFFFF;
                bits += 8;
                while (bits >= 5)
                {
                    bits -= 5;
                    result.Append(Base32Alphabet[(buffer >> bits) & 0x1F]);
                }
            }
            if (bits > 0) result.Append(Base32Alphabet[(buffer << (5 - bits)) & 0x1F]);
            return result.ToString();
        }
    }
}
