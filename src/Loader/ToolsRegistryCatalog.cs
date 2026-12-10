using WFAS.ToolsRegistry;

namespace PBCord.Loader
{
    internal static class ToolsRegistryCatalog
    {
        internal static ToolRegistry Create()
        {
            return new ToolRegistry(new[]
            {
                new ToolDefinition("PB_Low", ToolKind.Stable),
                new ToolDefinition("PB_Ceil", ToolKind.Stable),
                new ToolDefinition("PB_Edit", ToolKind.Stable),
                new ToolDefinition("PB_Update", ToolKind.Service),
                new ToolDefinition("PB_Clear", ToolKind.Retired),
                new ToolDefinition("PB_Back", ToolKind.Retired),
                new ToolDefinition("PB_Info", ToolKind.Retired)
            });
        }
    }
}
