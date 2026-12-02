// The five skins, colour for colour the same as the Windows app (the original PowerShell version, since removed from the repo T.MakeSkin).
using System;
using Avalonia.Media;

namespace Dawnloader.Ui
{
    public class Skin
    {
        public string Name;
        public bool Dark, Glass;
        public Color Bg, Bg2, Card, Border, Line, Text, Muted, Hint, Accent, AccentDark, AccentHover, AccentTint, AccentOff,
                     Ok, Warn, Bad, Soft, Hover, Down, BorderHover, Input, HeadA, HeadB, HeadText, HeadSub, HeadBtn,
                     LogoBg, LogoFg, LogoCut, Track, DangerBg, DangerHover, DangerBorder, TextOff, ColHead;
    }

    public static class Skins
    {
        static readonly Color W = Colors.White;
        static Color C(int r, int g, int b) { return Color.FromRgb((byte)r, (byte)g, (byte)b); }
        static Color A(int a, int r, int g, int b) { return Color.FromArgb((byte)a, (byte)r, (byte)g, (byte)b); }

        public static Skin Cur = Make(Default);
        public static event Action Changed;
        public static void Set(string name) { Cur = Make(name); if (Changed != null) Changed(); }

        public static Color Blend(Color x, Color y, double t) { return Color.FromRgb((byte)(x.R + (y.R - x.R) * t), (byte)(x.G + (y.G - x.G) * t), (byte)(x.B + (y.B - x.B) * t)); }
        public static IBrush B(Color c) { return new SolidColorBrush(c); }

        static Skin LightBase(string name)
        {
            var s = new Skin(); s.Name = name;
            s.Card = W; s.Input = W; s.DangerBg = W; s.DangerHover = C(254, 232, 233); s.DangerBorder = C(240, 170, 175);
            s.HeadText = W; s.HeadBtn = W; s.LogoBg = A(55, 255, 255, 255); s.LogoFg = W;
            s.Ok = C(22, 150, 74); s.Warn = C(205, 120, 6); s.Bad = C(200, 30, 40); s.TextOff = C(170, 175, 185);
            return s;
        }

        public const string Default = "Glass";
        public static readonly string[] Names = { "Crimson", "Midnight", "Glass", "Ocean", "Forest" };

        public static Skin Make(string name)
        {
            Skin s;
            switch (name)
            {
                case "Midnight":
                    s = new Skin(); s.Name = name; s.Dark = true;
                    s.Bg = s.Bg2 = C(17, 19, 24); s.Card = C(27, 30, 37); s.Border = s.Line = C(46, 51, 62);
                    s.Text = C(230, 233, 240); s.Muted = C(150, 158, 174); s.Hint = C(105, 112, 128);
                    s.Accent = C(240, 72, 92); s.AccentDark = C(200, 40, 60); s.AccentHover = C(250, 95, 112); s.AccentTint = C(58, 30, 38); s.AccentOff = C(110, 50, 60);
                    s.Ok = C(80, 205, 125); s.Warn = C(240, 170, 60); s.Bad = C(255, 110, 120);
                    s.Soft = C(40, 44, 54); s.Hover = C(36, 40, 49); s.Down = C(48, 53, 64); s.BorderHover = C(74, 81, 96); s.Input = C(21, 24, 30);
                    s.HeadA = C(42, 26, 36); s.HeadB = C(19, 21, 27); s.HeadText = C(242, 244, 248); s.HeadSub = C(160, 168, 184); s.HeadBtn = C(230, 233, 240);
                    s.LogoBg = s.Accent; s.LogoFg = W; s.LogoCut = s.Accent;
                    s.Track = C(44, 49, 60); s.DangerBg = C(27, 30, 37); s.DangerHover = C(60, 30, 36); s.DangerBorder = C(120, 50, 60);
                    s.TextOff = C(90, 96, 110); s.ColHead = C(31, 35, 43);
                    break;
                case "Glass":
                    s = new Skin(); s.Name = name; s.Glass = true;
                    s.Bg = C(188, 214, 255); s.Bg2 = C(238, 212, 250);
                    s.Card = A(150, 255, 255, 255); s.Border = A(215, 255, 255, 255); s.Line = C(206, 212, 240);
                    s.Text = C(28, 34, 62); s.Muted = C(80, 88, 122); s.Hint = C(130, 138, 165);
                    s.Accent = C(88, 86, 214); s.AccentDark = C(64, 62, 180); s.AccentHover = C(108, 106, 230); s.AccentTint = A(190, 236, 236, 255); s.AccentOff = C(170, 170, 230);
                    s.Ok = C(20, 135, 78); s.Warn = C(176, 102, 0); s.Bad = C(196, 36, 60);
                    s.Soft = A(150, 255, 255, 255); s.Hover = A(205, 255, 255, 255); s.Down = A(235, 240, 242, 255); s.BorderHover = C(160, 168, 220); s.Input = C(251, 251, 255);
                    s.HeadA = A(120, 255, 255, 255); s.HeadB = A(55, 255, 255, 255); s.HeadText = C(28, 34, 62); s.HeadSub = C(70, 78, 112); s.HeadBtn = C(28, 34, 62);
                    s.LogoBg = s.Accent; s.LogoFg = W; s.LogoCut = s.Accent;
                    s.Track = A(150, 255, 255, 255); s.DangerBg = A(200, 255, 255, 255); s.DangerHover = A(235, 255, 236, 240); s.DangerBorder = C(236, 176, 190);
                    s.TextOff = C(150, 156, 180); s.ColHead = C(241, 242, 253);
                    break;
                case "Ocean":
                    s = LightBase(name);
                    s.Bg = s.Bg2 = C(238, 247, 248); s.Border = s.Line = C(212, 229, 232);
                    s.Text = C(16, 40, 48); s.Muted = C(82, 112, 120); s.Hint = C(132, 160, 168);
                    s.Accent = C(8, 145, 178); s.AccentDark = C(14, 116, 144); s.AccentHover = C(6, 164, 202); s.AccentTint = C(224, 245, 250); s.AccentOff = C(140, 205, 222);
                    s.Soft = C(230, 242, 245); s.Hover = C(244, 250, 251); s.Down = C(220, 236, 240); s.BorderHover = C(160, 196, 204);
                    s.HeadA = C(8, 145, 178); s.HeadB = C(12, 52, 104); s.HeadSub = C(214, 240, 248); s.LogoCut = C(14, 116, 144);
                    s.Track = C(214, 230, 234); s.ColHead = C(244, 250, 251);
                    break;
                case "Forest":
                    s = LightBase(name);
                    s.Bg = s.Bg2 = C(240, 245, 241); s.Border = s.Line = C(216, 229, 220);
                    s.Text = C(24, 40, 30); s.Muted = C(92, 112, 100); s.Hint = C(140, 160, 148);
                    s.Accent = C(43, 138, 62); s.AccentDark = C(30, 110, 48); s.AccentHover = C(55, 158, 76); s.AccentTint = C(230, 245, 233); s.AccentOff = C(150, 200, 160);
                    s.Soft = C(232, 240, 234); s.Hover = C(246, 250, 247); s.Down = C(226, 237, 229); s.BorderHover = C(170, 196, 178);
                    s.HeadA = C(47, 140, 66); s.HeadB = C(12, 74, 44); s.HeadSub = C(214, 240, 222); s.LogoCut = C(30, 110, 48);
                    s.Track = C(222, 232, 225); s.ColHead = C(246, 250, 247);
                    break;
                default:
                    s = LightBase("Crimson");
                    s.Bg = s.Bg2 = C(243, 244, 247); s.Border = s.Line = C(226, 228, 234);
                    s.Text = C(28, 32, 42); s.Muted = C(105, 112, 128); s.Hint = C(150, 156, 168);
                    s.Accent = C(220, 38, 58); s.AccentDark = C(176, 22, 44); s.AccentHover = C(235, 50, 70); s.AccentTint = C(254, 236, 238); s.AccentOff = C(236, 160, 168);
                    s.Soft = C(238, 240, 244); s.Hover = C(246, 247, 250); s.Down = C(232, 234, 239); s.BorderHover = C(190, 194, 204);
                    s.HeadA = C(214, 32, 56); s.HeadB = C(120, 14, 38); s.HeadSub = C(255, 225, 230); s.LogoCut = C(190, 26, 50);
                    s.Track = C(226, 229, 235); s.ColHead = C(248, 249, 251);
                    break;
            }
            return s;
        }

    }
}
