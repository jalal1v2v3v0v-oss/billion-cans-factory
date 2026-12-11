using System.Collections.Generic;
using System.Text;

namespace BillionCansFactory.UI
{
    /// <summary>
    /// Arabic shaping for legacy Unity UI Text, which does not shape
    /// Arabic letters and does not do bidi reordering. <see cref="Visual"/>
    /// converts a logical Arabic string into a visual string of Arabic
    /// Presentation Forms-B glyphs in right-to-left display order, so
    /// the built-in Arial font renders it correctly. Latin digits and
    /// punctuation are kept as-is (digit runs are never reversed).
    ///
    /// The forms table is the continuous Unicode run U+FE80..U+FEFC:
    /// each letter's forms follow the previous letter's with no gaps,
    /// which is the check that the table is complete.
    /// </summary>
    public static class ArabicText
    {
        // (code, isolated, final, initial, medial); 0 = no such form.
        private static readonly Dictionary<char, int[]> Forms = new Dictionary<char, int[]>
        {
            { '\u0621', new[] { 0xFE80, 0, 0, 0 } },             // ء
            { '\u0622', new[] { 0xFE81, 0xFE82, 0, 0 } },       // آ
            { '\u0623', new[] { 0xFE83, 0xFE84, 0, 0 } },       // أ
            { '\u0624', new[] { 0xFE85, 0xFE86, 0, 0 } },       // ؤ
            { '\u0625', new[] { 0xFE87, 0xFE88, 0, 0 } },       // إ
            { '\u0626', new[] { 0xFE89, 0xFE8A, 0xFE8B, 0xFE8C } }, // ئ
            { '\u0627', new[] { 0xFE8D, 0xFE8E, 0, 0 } },       // ا
            { '\u0628', new[] { 0xFE8F, 0xFE90, 0xFE91, 0xFE92 } }, // ب
            { '\u0629', new[] { 0xFE93, 0xFE94, 0, 0 } },       // ة
            { '\u062A', new[] { 0xFE95, 0xFE96, 0xFE97, 0xFE98 } }, // ت
            { '\u062B', new[] { 0xFE99, 0xFE9A, 0xFE9B, 0xFE9C } }, // ث
            { '\u062C', new[] { 0xFE9D, 0xFE9E, 0xFE9F, 0xFEA0 } }, // ج
            { '\u062D', new[] { 0xFEA1, 0xFEA2, 0xFEA3, 0xFEA4 } }, // ح
            { '\u062E', new[] { 0xFEA5, 0xFEA6, 0xFEA7, 0xFEA8 } }, // خ
            { '\u062F', new[] { 0xFEA9, 0xFEAA, 0, 0 } },       // د
            { '\u0630', new[] { 0xFEAB, 0xFEAC, 0, 0 } },       // ذ
            { '\u0631', new[] { 0xFEAD, 0xFEAE, 0, 0 } },       // ر
            { '\u0632', new[] { 0xFEAF, 0xFEB0, 0, 0 } },       // ز
            { '\u0633', new[] { 0xFEB1, 0xFEB2, 0xFEB3, 0xFEB4 } }, // س
            { '\u0634', new[] { 0xFEB5, 0xFEB6, 0xFEB7, 0xFEB8 } }, // ش
            { '\u0635', new[] { 0xFEB9, 0xFEBA, 0xFEBB, 0xFEBC } }, // ص
            { '\u0636', new[] { 0xFEBD, 0xFEBE, 0xFEBF, 0xFEC0 } }, // ض
            { '\u0637', new[] { 0xFEC1, 0xFEC2, 0xFEC3, 0xFEC4 } }, // ط
            { '\u0638', new[] { 0xFEC5, 0xFEC6, 0xFEC7, 0xFEC8 } }, // ظ
            { '\u0639', new[] { 0xFEC9, 0xFECA, 0xFECB, 0xFECC } }, // ع
            { '\u063A', new[] { 0xFECD, 0xFECE, 0xFECF, 0xFED0 } }, // غ
            { '\u0641', new[] { 0xFED1, 0xFED2, 0xFED3, 0xFED4 } }, // ف
            { '\u0642', new[] { 0xFED5, 0xFED6, 0xFED7, 0xFED8 } }, // ق
            { '\u0643', new[] { 0xFED9, 0xFEDA, 0xFEDB, 0xFEDC } }, // ك
            { '\u0644', new[] { 0xFEDD, 0xFEDE, 0xFEDF, 0xFEE0 } }, // ل
            { '\u0645', new[] { 0xFEE1, 0xFEE2, 0xFEE3, 0xFEE4 } }, // م
            { '\u0646', new[] { 0xFEE5, 0xFEE6, 0xFEE7, 0xFEE8 } }, // ن
            { '\u0647', new[] { 0xFEE9, 0xFEEA, 0xFEEB, 0xFEEC } }, // ه
            { '\u0648', new[] { 0xFEED, 0xFEEE, 0, 0 } },       // و
            { '\u0649', new[] { 0xFEEF, 0xFEF0, 0, 0 } },       // ى
            { '\u064A', new[] { 0xFEF1, 0xFEF2, 0xFEF3, 0xFEF4 } }, // ي
        };

        /// <summary>Shape one logical Arabic string into visual (RTL)
        /// order. Multi-line strings are shaped line by line: shaping
        /// the whole block at once glued the newline into a token and
        /// reversed it, swapping line order and flipping digits
        /// (order card showed "03/0", user screenshot 2026-12-11).</summary>
        public static string Visual(string logical)
        {
            if (string.IsNullOrEmpty(logical)) return logical;
            if (logical.IndexOf('\n') >= 0)
            {
                string[] lines = logical.Split('\n');
                for (int i = 0; i < lines.Length; i++)
                    lines[i] = Visual(lines[i]);
                return string.Join("\n", lines);
            }

            // 1) Shape letters (presentation forms + lam-alef ligatures).
            var shaped = new StringBuilder(logical.Length);
            for (int i = 0; i < logical.Length; i++)
            {
                char c = logical[i];
                if (!Forms.TryGetValue(c, out int[] f))
                {
                    shaped.Append(c);
                    continue;
                }
                // Lam-Alef ligature (لا / لأ / لإ / لآ).
                if (c == '\u0644' && i + 1 < logical.Length)
                {
                    char next = logical[i + 1];
                    int ligIso = 0, ligFin = 0;
                    if (next == '\u0627') { ligIso = 0xFEFB; ligFin = 0xFEFC; }
                    else if (next == '\u0623') { ligIso = 0xFEF5; ligFin = 0xFEF6; }
                    else if (next == '\u0625') { ligIso = 0xFEF7; ligFin = 0xFEF8; }
                    else if (next == '\u0622') { ligIso = 0xFEF9; ligFin = 0xFEFA; }
                    if (ligIso != 0)
                    {
                        bool ligPrevJoins = i > 0 && JoinsForward(logical[i - 1]);
                        shaped.Append((char)(ligPrevJoins ? ligFin : ligIso));
                        i++; // consume the alef
                        continue;
                    }
                }
                bool prevJoins = i > 0 && JoinsForward(logical[i - 1]);
                bool nextJoins = i + 1 < logical.Length && JoinsForward(c) && Forms.ContainsKey(logical[i + 1]);
                int form;
                if (prevJoins && nextJoins) form = f[3];      // medial
                else if (prevJoins) form = f[1];               // final
                else if (nextJoins) form = f[2];               // initial
                else form = f[0];                              // isolated
                shaped.Append((char)(form != 0 ? form : c));
            }

            // 2) Bidi: reverse Arabic tokens, keep digit/punct tokens, reverse token order.
            string[] tokens = shaped.ToString().Split(' ');
            var result = new StringBuilder(logical.Length + 4);
            for (int t = tokens.Length - 1; t >= 0; t--)
            {
                if (t != tokens.Length - 1) result.Append(' ');
                string tok = tokens[t];
                result.Append(ContainsArabic(tok) ? Reverse(tok) : tok);
            }
            return result.ToString();
        }

        /// <summary>Display helper: Arabic text is shaped, anything else passes through.</summary>
        public static string Display(string text, bool arabic)
        {
            if (!arabic || string.IsNullOrEmpty(text)) return text;
            return ContainsArabic(text) ? Visual(text) : text;
        }

        public static bool ContainsArabic(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            foreach (char c in s)
                if ((c >= '\u0600' && c <= '\u06FF') || (c >= '\uFE70' && c <= '\uFEFF')) return true;
            return false;
        }

        private static bool JoinsForward(char c)
        {
            // A letter joins to the next one iff it has initial/medial forms.
            return Forms.TryGetValue(c, out int[] f) && (f[2] != 0 || f[3] != 0);
        }

        private static string Reverse(string s)
        {
            char[] a = s.ToCharArray();
            System.Array.Reverse(a);
            return new string(a);
        }
    }
}
