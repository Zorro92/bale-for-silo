# Bale privacy policy

Last updated: 2026-11-29

Bale is a client for [Silo](https://siloserver.org), a self-hosted media server. It is made by Bale's maintainer
([Zorro92](https://github.com/Zorro92)) and is not affiliated with or endorsed by the Silo project. This policy
covers the Bale app for Xbox.

## The short version

Bale has no analytics, telemetry, crash reporting, advertising or accounts of its own, and the maintainer receives
nothing from the app. Bale talks to the Silo server you sign in to, and loads a few images and trailers from the
services listed below. Nothing is sold or shared for any other purpose.

## What goes to your Silo server

To sign you in and play your media, Bale sends the server you choose:

- your sign-in details, and the session tokens the server gives back;
- the profile you pick, what you browse and search for, and what you play, including how far you got, so the
  server can keep your progress and Continue Watching;
- settings that Silo keeps for your profile, such as preferred audio and subtitle languages;
- details about the console: its name and model, a random device ID created when Bale is installed, the app's name,
  version and release channel, and what video and audio formats the console can play.

Whoever runs that server controls this data, and their own policies apply to it. Bale does not send it anywhere
else.

## What goes to other services

Some pictures and videos come straight from other services. Each of them sees your console's IP address and which
image or video was asked for, as any website would:

| Service | When | What it receives |
|---|---|---|
| [DiceBear](https://www.dicebear.com) | Showing or choosing one of the preset profile avatars | The avatar's style and its random seed |
| [TMDB](https://www.themoviedb.org/privacy-policy) | Showing posters and backdrops on the Requests pages | Which image is shown |
| [YouTube](https://policies.google.com/privacy) | Showing trailer thumbnails on a title page | Which trailer's thumbnail is shown |
| [YouTube](https://policies.google.com/privacy) | Opening a trailer | The trailer you chose, opened in the YouTube app or a browser |

If your server points artwork at another address, Bale loads it from there.

To find Silo servers on your home network, Bale listens for the announcements servers make on the local network.
That stays on your network.

## What stays on your console

Bale keeps these in its own app storage on the console:

- your session tokens, in Windows' protected credential store;
- the servers you've added, and any permission you gave to connect to a server without encryption;
- your Bale settings, such as Home row order and the profile to start with;
- copies of artwork and Home rows, so pages open quickly;
- progress updates the server hasn't received yet, sent when it can be reached again;
- a small log of what the app did, which never leaves the console.

Uninstalling Bale deletes all of it. Signing out removes that server's sign-in.

## Unencrypted connections

Bale connects to your server over HTTPS when it can. If a server only offers plain HTTP, Bale asks you first and
warns that your password and what you watch will be sent unencrypted. It only connects that way to servers you've
allowed.

## Children

Bale collects nothing itself. What a Silo server keeps about each profile, including children's profiles, is up to
whoever runs it.

## Changes

If Bale ever adds a feature that sends information somewhere new, such as diagnostic reports, it will be off until
you turn it on, and this policy will be updated before that version is released. Changes are listed in this file's
[history](https://github.com/getbale/bale-for-silo/commits/main/PRIVACY.md).

## Contact

Questions about this policy: open an issue at
[github.com/getbale/bale-for-silo](https://github.com/getbale/bale-for-silo/issues).
