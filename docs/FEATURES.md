# SoftEther VPN Manager - feature list and native-app plan

Reference for the native rewrite. The same document is saved in the "Android Apps" Claude Project
(softether-feature-list.md). The existing MAUI app is the parity reference until both native apps
match it, then it is deleted.

Targets: native Android (.NET for Android, Views + Material Components) and native Windows (WinUI 3),
both C#, sharing SoftEther.Rpc and SoftEther.App.Core (storage, connection cache, view models).

Build order: 1) core + view models, 2) Android, 3) Windows, 4) delete MAUI project.

See the Project copy for the full per-screen feature list.

## Android app status (src/SoftEther.Android)
All screens above are implemented as native Activities over the shared view models: servers list, onboarding,
add server (certificate pinning), dashboard, listeners, TCP connections, OpenVPN/SSTP (+ client config saved via the
system file picker), Dynamic DNS, hub detail, groups, access list, trusted CAs, RADIUS, MAC/IP tables, SecureNAT,
cascade links, hub logs, sessions, users (6 auth types + policy).
Not yet built/run: the project has not been compiled on a device yet - first build may need small binding fixes.
