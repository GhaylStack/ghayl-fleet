import { Stack } from "expo-router";
import { SafeAreaProvider } from "react-native-safe-area-context";
import { Provider } from "../src/ui";
export default function Layout() {
  return (
    <SafeAreaProvider>
      <Provider>
        <Stack screenOptions={{ headerShown: false, animation: "fade" }} />
      </Provider>
    </SafeAreaProvider>
  );
}
