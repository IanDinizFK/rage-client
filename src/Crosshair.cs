using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Rage
{
    /// Codigo de mira do CS2 desde 09/2026: "CS" e 44 letras, 32 bytes, medidas em pixels.
    /// Formato conferido com github.com/akiver/csgo-sharecode (MIT). Os codigos CSGO-... sao do sistema antigo.
    public class Crosshair
    {
        const string Letters = "ABCDEFGHJKLMNOPQRSTUVWXYZabcdefhijkmnopqrstuvwxyz23456789";
        public int Style, Outline, R, G, B, A, OutR, OutG, OutB, OutA, Gap, Length, Thickness, Spread, SplitDist, ScreenHeight;
        public bool Recoil, Dot, T, ScopeColor; public double SplitInner, SplitOuter, SplitRatio, ScopeDot;

        public static bool Old(string code) { return Regex.IsMatch((code ?? "").Trim(), @"^CSGO(-[" + Letters + @"]{5}){5}\z"); }
        /// null = nao e um codigo valido.
        public static Crosshair Read(string code)
        {
            code = (code ?? "").Trim(); if (!Regex.IsMatch(code, "^CS[" + Letters + @"]{44}\z")) return null;
            var b = new byte[32]; // base 57, a ultima letra e a mais alta; b[0] e o byte mais alto
            for (int i = code.Length - 1; i >= 2; i--)
            {
                int carry = Letters.IndexOf(code[i]); for (int j = 31; j >= 0; j--) { carry += b[j] * 57; b[j] = (byte)carry; carry >>= 8; }
                if (carry != 0) return null;
            }
            int sum = 0; for (int i = 1; i < 32; i++) sum += b[i]; if ((byte)sum != b[0] || b[1] != 1) return null;
            int high = b[2] | b[3] << 8, bits = b[18] | b[19] << 8 | b[20] << 16 | b[21] << 24; if (high == 0) return null;
            return new Crosshair
            {
                ScreenHeight = Math.Max(240, high), Style = Math.Min(9, b[4] & 31), Recoil = (b[4] & 32) != 0, Dot = (b[4] & 64) != 0, T = (b[4] & 128) != 0,
                R = b[5], G = b[6], B = b[7], A = b[8], OutR = b[9], OutG = b[10], OutB = b[11], OutA = b[12], Thickness = Math.Min(32, b[13] & 63), Outline = Math.Min(2, b[13] >> 6),
                Gap = Math.Max(-3840, Math.Min(3840, (int)(short)(b[14] | b[15] << 8))), Length = b[16], Spread = b[17], SplitDist = bits & 127,
                SplitInner = Math.Min(100, bits >> 7 & 127) / 100.0, SplitOuter = (Math.Min(70, bits >> 14 & 127) + 30) / 100.0, SplitRatio = Math.Min(100, bits >> 21 & 127) / 100.0,
                ScopeColor = (bits >> 28 & 1) != 0, ScopeDot = Math.Min(2, (b[22] + 10) / 100.0)
            };
        }
        /// So nomes conhecidos e numeros ja limitados: nada do texto colado chega ao .cfg.
        public List<string[]> Commands()
        {
            var l = new List<string[]>(); Action<string, double> add = (n, v) => l.Add(new[] { n, v.ToString("0.##", CultureInfo.InvariantCulture) }); Func<bool, double> yes = x => x ? 1 : 0;
            add("cl_crosshair_screen_height", ScreenHeight); add("cl_crosshairstyle", Style); add("cl_crosshair_length", Length); add("cl_crosshair_thickness", Thickness); add("cl_crosshair_gap", Gap);
            add("cl_crosshairdot", yes(Dot)); add("cl_crosshair_t", yes(T)); add("cl_crosshair_recoil", yes(Recoil)); add("cl_crosshair_drawoutline", Outline);
            add("cl_crosshaircolor_r", R); add("cl_crosshaircolor_g", G); add("cl_crosshaircolor_b", B); add("cl_crosshaircolor_a", A);
            add("cl_crosshairoutline_r", OutR); add("cl_crosshairoutline_g", OutG); add("cl_crosshairoutline_b", OutB); add("cl_crosshairoutline_a", OutA);
            add("cl_crosshair_dynamic_spread_limit", Spread); add("cl_crosshair_dynamic_splitdist", SplitDist); add("cl_crosshair_dynamic_splitalpha_innermod", SplitInner); add("cl_crosshair_dynamic_splitalpha_outermod", SplitOuter); add("cl_crosshair_dynamic_maxdist_splitratio", SplitRatio);
            add("cl_ironsight_dot_scale", ScopeDot); add("cl_ironsight_usecrosshaircolor", yes(ScopeColor)); return l;
        }
        /// O numero do pro so serve para o DPI dele.
        public static double Sens(double proDpi, double proSens, double myDpi) { return myDpi < 50 || myDpi > 32000 ? 0 : Math.Round(proDpi * proSens / myDpi, 3); }
    }
}
