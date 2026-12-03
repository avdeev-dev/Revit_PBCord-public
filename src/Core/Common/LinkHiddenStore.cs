using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.ExtensibleStorage;

namespace PBCord
{
    /// <summary>Элемент связи, скрытый плагином на виде.</summary>
    public class HiddenRec
    {
        public long InstId;          // экземпляр связи в основной модели
        public string UniqueId;      // элемент внутри связанной модели
        public string Category, Link;

        public string Serialize() => $"{InstId}|{UniqueId}|{Category}|{Link}";
        public static HiddenRec Parse(string s)
        {
            var p = s.Split('|');
            return p.Length >= 4 && long.TryParse(p[0], out long id)
                ? new HiddenRec { InstId = id, UniqueId = p[1], Category = p[2], Link = p[3] } : null;
        }
        public string Key => InstId + "|" + UniqueId;
    }

    /// <summary>
    /// Список скрытых плагином элементов связей — хранится в самом виде (расширенное хранилище),
    /// поэтому переживает сохранение и синхронизацию. Revit API не умеет сам определить,
    /// какие элементы связи скрыты на виде, поэтому без этого списка вернуть их нельзя.
    /// </summary>
    public static class LinkHiddenStore
    {
        static readonly Guid SchemaGuid = new Guid("AAF54879-CAE1-4C25-BE51-E6ACC40B47BD");

        public static List<HiddenRec> Load(View v)
        {
            try
            {
                Schema s = Schema.Lookup(SchemaGuid);
                if (s == null) return new List<HiddenRec>();
                Entity e = v.GetEntity(s);
                if (!e.IsValid()) return new List<HiddenRec>();
                return e.Get<IList<string>>("Items").Select(HiddenRec.Parse).Where(r => r != null).ToList();
            }
            catch { return new List<HiddenRec>(); }
        }

    }
}
