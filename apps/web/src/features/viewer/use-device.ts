import { deviceResponseSchema } from "@ctrlsmart/protocol";
import { useQuery } from "@tanstack/react-query";
import { apiRequest } from "../../shared/api/api-client";

/** One device, for the viewer's title bar. */
export function useDevice(deviceId: string) {
  return useQuery({
    queryKey: ["devices", deviceId],
    queryFn: async () =>
      (await apiRequest(`/api/devices/${encodeURIComponent(deviceId)}`, deviceResponseSchema))
        .device,
  });
}
