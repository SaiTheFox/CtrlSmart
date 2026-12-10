import { deviceListResponseSchema } from "@ctrlsmart/protocol";
import { useQuery } from "@tanstack/react-query";
import { apiRequest } from "../../shared/api/api-client";

/** How often the device list refreshes (brief §9.1). */
export const DEVICE_LIST_REFRESH_MS = 15_000;

export const DEVICES_QUERY_KEY = ["devices"] as const;

/** The enrolled devices, refreshed every 15 s so status changes show up on their own. */
export function useDevices() {
  return useQuery({
    queryKey: DEVICES_QUERY_KEY,
    queryFn: async () => (await apiRequest("/api/devices", deviceListResponseSchema)).devices,
    refetchInterval: DEVICE_LIST_REFRESH_MS,
  });
}
