using System.Runtime.CompilerServices;
using GhaylFleet.Framework.Web.Modules;

[assembly: FshModule(typeof(GhaylFleet.Modules.Chat.ChatModule), 800)]
[assembly: InternalsVisibleTo("Chat.Tests")]
[assembly: InternalsVisibleTo("Integration.Tests")]
