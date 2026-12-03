// Adapted from PBCord 42dc8238e64c42f7a545915fd37a0c8523dd1e41
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace WFAS.UI
{
    // Ported from WFAS_Tools Alpha commit 725efca2824a3b20f74af8ca343ea5a858e95cc5.
    // Original Fluent-inspired outlines on a 32-unit grid. No external fonts or assets.
    // Render on the calling UI thread, freeze and cache only bounded 16/32 px variants.
    internal static class FluentRibbonIcons
    {
        static readonly Dictionary<string,string[]> Art = new Dictionary<string,string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["about"] = new[] { "M16,3 A13,13 0 1 1 15.99,3 Z M16,14 V23", "M16,8 V10" },
            ["lowheight"] = new[] { "M4,6 H28 V11 H4 Z M4,25 H28 M16,12 L23,23 H9 Z", "M16,16 V19 M16,21 V22" },
            ["rename"] = new[] { "M5,7 H23 V25 H5 Z M9,12 H16 M9,17 H14", "M16,22 L26,12 L29,15 L19,25 L15,26 Z" },
            ["ceiling"] = new[] { "M4,8 L16,3 L28,8 L16,13 Z M4,8 V13 L16,19 L28,13 V8 M4,21 L16,27 L28,21", "M16,19 V27" },
            ["rollback"] = new[] { "M7,10 H18 A10,10 0 0 1 18,28 H10 M7,10 L14,3 M7,10 L14,17", "" },
            ["update"] = new[] { "M5,14 A11,11 0 0 1 25,8 L28,11 M28,4 V11 H21 M27,19 A11,11 0 0 1 7,24 L4,21 M4,28 V21 H11", "M16,10 V21 M12,17 L16,21 L20,17" },
        };
        static readonly Dictionary<string,string> Legacy = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase)
        {
            ["ceiling"] = "lowheight",
            ["network"] = "risers",
            ["docaudit"] = "autotag",
            ["alignlink"] = "align",
            ["rollback"] = "repeat",
            ["update"] = "repeat",
            ["access"] = "settings",
            ["logs"] = "about",
            ["ribbon"] = "settings",
            ["settingslink"] = "settings",
        };
        static readonly Dictionary<string,BitmapSource> Cache = new Dictionary<string,BitmapSource>(StringComparer.OrdinalIgnoreCase);
        static readonly object Gate = new object();
        internal static IEnumerable<string> Keys => Art.Keys.OrderBy(k=>k,StringComparer.Ordinal);

        internal static string LegacyFile(string file)
        {
            if(!TryName(file,out var key,out var size)||!Legacy.TryGetValue(key,out var old))return file;
            return old+size+".png";
        }

        static bool TryName(string file,out string key,out int size)
        {
            key=null;size=0;
            if(string.IsNullOrEmpty(file)||!file.EndsWith(".png",StringComparison.OrdinalIgnoreCase)||file.Length<=6)return false;
            int n=file.Length-6;
            if(!int.TryParse(file.Substring(n,2),out size)||(size!=16&&size!=32))return false;
            key=file.Substring(0,n);
            return true;
        }

        internal static BitmapSource Get(string file,bool dark)
        {
            if(!TryName(file,out var key,out var size)||!Art.TryGetValue(key,out var paths))return null;
            string id=key+size+(dark?"d":"l");
            lock(Gate)
            {
                if(Cache.TryGetValue(id,out var cached))return cached;
                var normal=dark?Color.FromRgb(214,223,231):Color.FromRgb(65,78,90);
                var accent=dark?Color.FromRgb(151,186,207):Color.FromRgb(51,104,134);
                // State distinction relies on a check or dash, not colour alone.
                var visual=new DrawingVisual();
                using(var dc=visual.RenderOpen())
                {
                    dc.PushTransform(new ScaleTransform(size/32.0,size/32.0));
                    dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,32,32));
                    Draw(dc,paths[0],normal,size==16?2.5:2.0);
                    if(!string.IsNullOrEmpty(paths[1]))Draw(dc,paths[1],accent,size==16?2.5:2.0);
                    dc.Pop();
                }
                var bmp=new RenderTargetBitmap(size,size,96,96,PixelFormats.Pbgra32);
                bmp.Render(visual);bmp.Freeze();
                Cache[id]=bmp;
                return bmp;
            }
        }

        static void Draw(DrawingContext dc,string path,Color color,double thickness)
        {
            var geometry=System.Windows.Media.Geometry.Parse(path);
            var brush=new SolidColorBrush(color);brush.Freeze();
            var pen=new Pen(brush,thickness){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
            pen.Freeze();
            dc.DrawGeometry(null,pen,geometry);
        }
    }
}
