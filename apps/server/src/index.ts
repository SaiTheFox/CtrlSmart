import { createApp } from "./app";

export { DeviceHub } from "./durable-objects/device-hub";

// Workers require the fetch handler as the module's default export.
export default createApp();
