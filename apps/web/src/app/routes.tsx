import { type RouteObject, redirect } from "react-router";
import { DeviceListPage } from "../features/devices/DeviceListPage";
import { EnrollmentPage } from "../features/enrollment/EnrollmentPage";
import { AppLayout } from "./AppLayout";
import { PATHS } from "./paths";

/** The route table. Kept apart from the browser router so tests can use a memory router. */
export const routes: RouteObject[] = [
  {
    path: "/",
    element: <AppLayout />,
    children: [
      { index: true, loader: () => redirect(PATHS.devices) },
      { path: PATHS.devices, element: <DeviceListPage /> },
      { path: PATHS.enrollment, element: <EnrollmentPage /> },
    ],
  },
];
