using System.Runtime.CompilerServices;
using GhaylFleet.Framework.Web.Modules;

[assembly: GhaylModule(typeof(GhaylFleet.Modules.Notifications.NotificationsModule), 750)]
[assembly: InternalsVisibleTo("Notifications.Tests")]
[assembly: InternalsVisibleTo("Integration.Tests")]
