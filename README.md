# SoftEther VPN Manager (Android and Windows)

[![Latest release](https://img.shields.io/github/v/release/ahmar20/softether-vpn-manager?label=release&color=brightgreen)](https://github.com/ahmar20/softether-vpn-manager/releases/latest)
[![Downloads (total)](https://img.shields.io/github/downloads/ahmar20/softether-vpn-manager/total?label=downloads%20%28total%29)](https://github.com/ahmar20/softether-vpn-manager/releases)
[![Downloads (latest)](https://img.shields.io/github/downloads/ahmar20/softether-vpn-manager/latest/total?label=downloads%20%28latest%29)](https://github.com/ahmar20/softether-vpn-manager/releases/latest)
[![License](https://img.shields.io/github/license/ahmar20/softether-vpn-manager)](LICENSE)
[![Stars](https://img.shields.io/github/stars/ahmar20/softether-vpn-manager?style=flat)](https://github.com/ahmar20/softether-vpn-manager/stargazers)
[![Forks](https://img.shields.io/github/forks/ahmar20/softether-vpn-manager?style=flat)](https://github.com/ahmar20/softether-vpn-manager/network/members)
[![Open issues](https://img.shields.io/github/issues/ahmar20/softether-vpn-manager)](https://github.com/ahmar20/softether-vpn-manager/issues)
[![Last commit](https://img.shields.io/github/last-commit/ahmar20/softether-vpn-manager)](https://github.com/ahmar20/softether-vpn-manager/commits)
[![Top language](https://img.shields.io/github/languages/top/ahmar20/softether-vpn-manager)](#)
![Platform](https://img.shields.io/badge/platform-Android%208.0%2B-3DDC84?logo=android&logoColor=white)
![.NET](https://img.shields.io/badge/.NET%20for%20Android-net10.0-512BD4?logo=dotnet&logoColor=white)

A free, open-source Android and Windows app for managing [SoftEther VPN](https://www.softether.org/) servers and clients. It was built because the only official option is a desktop admin tool, and most SoftEther VPN servers/clients run headless on a router or a Linux box (this project started out managing one running on OpenWrt).

The project is based on the .Net for Android, and Windows version will be based on WinUI 3 (which is currently under works). 

> **Status: early and actively developed.** The feature list below is implemented, but not all of the features have been fully tested.
> Expect rough edges. Bug reports and pull requests are very welcome.

## What it does

**VPN Server Management** (talks to your local SoftEther server's JSON-RPC admin API over default port 5555):
- Add a server by host/port/admin password; pins the server's TLS certificate fingerprint.
- Dashboard: server info, capabilities, listeners, TCP connections, OpenVPN/SSTP config (generate and share a client `.ovpn`), Dynamic DNS.
- Per-hub management: online/offline, groups, access lists, trusted CAs, RADIUS, MAC/IP tables, SecureNAT, cascade links, hub logs, live sessions, and users (all 6 auth types + security policy as per SoftEther API Docs).
- UI for Managing Server Interface:

<img width="162" height="360" alt="Home" src="https://github.com/user-attachments/assets/3daa3264-7894-4bfd-b9f1-a456ab7d94e8" /> <img width="162" height="360" alt="Server Status" src="https://github.com/user-attachments/assets/fa0cdca6-2a25-4ac4-bfb0-276ee5416354" /> <img width="162" height="360" alt="Server Status 2" src="https://github.com/user-attachments/assets/db647db7-9ae4-4f5d-a61c-b381bef8ca86" /> <img width="162" height="360" alt="Server Status 3" src="https://github.com/user-attachments/assets/13e764af-13c3-461d-ae26-5fdd0f7fe587" /> <img width="162" height="360" alt="Server Listeners" src="https://github.com/user-attachments/assets/439ae6f4-ad19-4b9c-afc1-f83347d4418c" /> <img width="162" height="360" alt="Server TCP Connections" src="https://github.com/user-attachments/assets/b47781f0-6135-48a9-ac9f-bf2f847b26ee" /> <img width="162" height="360" alt="Server Hub Overview" src="https://github.com/user-attachments/assets/1ea80911-e853-4e47-9c66-cc6eee70aa60" /> <img width="162" height="360" alt="Hub Groups" src="https://github.com/user-attachments/assets/4a66d4f8-c686-4569-8719-ac25bfbabce9" /> <img width="162" height="360" alt="Hub Access Rules" src="https://github.com/user-attachments/assets/6323cc7a-cc17-49c6-ae47-debd3ba872aa" /> <img width="162" height="360" alt="Hub RADIUS Server" src="https://github.com/user-attachments/assets/64e66d89-e140-45e2-bfc1-6469ef58dd6a" /> <img width="162" height="360" alt="Hub MAC / IP Tables" src="https://github.com/user-attachments/assets/6491926c-d008-4cbc-82e7-33a2512a4cd5" /> <img width="162" height="360" alt="Hub SecureNAT" src="https://github.com/user-attachments/assets/c7b7c232-68bb-4b10-9035-27abe36d1b6c" /> <img width="162" height="360" alt="Hub Cascade Links" src="https://github.com/user-attachments/assets/dd16d811-ad86-457c-9558-000c19a0bdfa" /> <img width="162" height="360" alt="Hub Logs" src="https://github.com/user-attachments/assets/31d62c39-a76a-4851-bfa4-e3b945a78387" /> <img width="162" height="360" alt="Hub Users" src="https://github.com/user-attachments/assets/dce8b59f-0e9b-46d8-a1f7-0b3ff7a6e818" /> <img width="162" height="360" alt="Hub Add User" src="https://github.com/user-attachments/assets/98398e06-1091-41c2-991f-e09378dbeaa6" />

**VPN Client Management** (talks to a SoftEther VPN *Client's* own admin protocol — a separate, undocumented, plaintext TCP protocol, not the server's API):
- Saved connections ("accounts"): add/edit/delete, connect/disconnect, live status (cipher, traffic, uptime).
- Browse [VPN Gate](https://www.vpngate.net/)'s public server list and import one as a connection with one tap — no manual host/port/hub lookup needed.
- Virtual network adapters: create/delete/enable/disable.
- Client-wide settings: remote management, keep-alive pinger, TunnelCrack protection.

> **Security note:** the SoftEther VPN Client's management protocol has no encryption at all.
> this is a limitation of SoftEther's own client protocol, not this app. Only point this app at a SoftEther VPN Client's management port over a network you trust (e.g. localhost or your own LAN), never over open internet.
> There may be a possibility that this can be reached through reverse-proxy setup over the internet but this has not been tested.

## Requirements

- Android 8.0 (API 26) or later
- A SoftEther VPN Server and/or VPN Client you have admin access to.

## Building from source

1. Install Visual Studio 2022 (17.8+) with the **.NET Multi-platform App UI development** workload, or
   just the .NET SDK with the `dotnet workload install android` command.
2. Clone the repo and open `Softether-VPN-App.slnx`.
3. Set **SoftEther.Android** as the startup project and build/deploy to a device or emulator (API 26+).

The solution has four projects:
| Project | What it is |
|---|---|
| `SoftEther.Rpc` | RPC clients for both protocols (server JSON-RPC, client PACK/TCP) — no UI, no Android / Windows dependency |
| `SoftEther.App.Core` | Shared storage and view models — also no UI, no Android / Windows dependency |
| `src/SoftEther.Android` | The native Android app itself |
| `SoftEtherManager.ConsoleTest` | A small console tool for poking at the RPC layer directly, without building the Android / Windows app |

This split is deliberate: a native Windows app (WinUI 3) sharing `SoftEther.Rpc` and `SoftEther.App.Core` is planned next.

## Installing without building

Prebuilt APKs are attached to each [Release](../../releases) — download the `.apk`, and install it. These are not published to the Play Store yet.

## Contributing

Issues and pull requests are welcome — this is a hobby project so there's probably plenty left to do (see the Status note above). If you're verifying against SoftEther's own RPC behavior, the `SoftEther.Rpc` project's comments cite the exact source functions/structs each call was checked against.

## License

MIT - see [LICENSE](LICENSE).
