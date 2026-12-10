import { useParams } from "react-router-dom";
import { FleetProvider } from "./ui";
import { FleetOverview } from "./overview";
import { ResourcePage } from "./resources";
import { FleetReports } from "./reports";
import { FleetChargingPage } from "./charging";
import { FleetSettingsPage } from "./settings";
import { VehiclePage } from "./vehicle";
import { isResource } from "./model";
import { NotFoundPage } from "@/pages/not-found";
import { FleetSetup } from "./setup";
export function FleetPage() {
  const { section, id } = useParams();
  const content =
    id && section === "vehicles" ? (
      <VehiclePage />
    ) : !section ? (
      <FleetOverview />
    ) : section === "charging" ? (
      <FleetChargingPage />
    ) : section === "reports" ? (
      <FleetReports />
    ) : section === "settings" ? (
      <FleetSettingsPage />
    ) : section === "setup" ? (
      <FleetSetup />
    ) : isResource(section) ? (
      <ResourcePage key={section} resource={section} />
    ) : (
      <NotFoundPage />
    );
  return <FleetProvider>{content}</FleetProvider>;
}
