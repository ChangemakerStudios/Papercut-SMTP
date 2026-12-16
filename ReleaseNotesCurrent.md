# Release Notes

## Papercut SMTP v8.3.0 [Unreleased]

### Before You Update

- **Windows Service Web UI Only on This Machine** - The Windows Service's web UI now listens on `localhost:8080`, so only this machine can reach it. Before, it listened on every network interface, though the web UI has no login. If you open it from other machines, set `Urls` to `http://0.0.0.0:8080` in `appsettings.json`, and only on a network you trust or behind a proxy that requires sign-in. The Docker image is unchanged; its examples now publish the web UI on `127.0.0.1` only. (Thanks, glyphanchor, for the report!)

## Papercut SMTP v8.2.1 [2026-12-15]

### Security

- **Please Update** - Fixes for more reports from security researchers. (Thanks!)
- **Script in Email Attachments** - An email could include an HTML part with a file name Papercut couldn't use, such as `/`. Papercut then showed that part as a web page instead of downloading it, and a script in it ran as Papercut, where it could read your mail and change your rules, if you clicked a link to it in the email. Email parts and raw messages now always download, and can't run script even when opened directly. See [GHSA-8wwm-c248-5f7c](https://github.com/ChangemakerStudios/Papercut-SMTP/security/advisories/GHSA-8wwm-c248-5f7c). Reported by rexpository.
- **Postmark Tokens in Rules and the Log** - Postmark uses one API token as both the SMTP username and password. Papercut hid the password but showed the username in the Rules API and in the log after a failed send. When a rule's username is the same as its password, Papercut now hides it too. See [GHSA-mhcf-47q5-72q6](https://github.com/ChangemakerStudios/Papercut-SMTP/security/advisories/GHSA-mhcf-47q5-72q6) and [GHSA-mv2x-f2rj-cv93](https://github.com/ChangemakerStudios/Papercut-SMTP/security/advisories/GHSA-mv2x-f2rj-cv93). Reported by rexpository.
- **Saved Password Kept for a Name With a Trailing Dot** - 8.2.0's new server name check ignored a trailing dot, but `smtp.example.` and `smtp.example` can reach different servers. Changing a rule's server that way now clears its saved password. See [GHSA-x2w6-8mf7-8rgh](https://github.com/ChangemakerStudios/Papercut-SMTP/security/advisories/GHSA-x2w6-8mf7-8rgh). Reported by garnetarc.

### Bug Fixes

- **MCP Address Behind a Proxy** - Behind a reverse proxy that handles HTTPS, the MCP address in Options showed `http://`. It now shows `https://` when the proxy sends `X-Forwarded-Proto: https`. (Thanks, garnetarc!)

## Papercut SMTP v8.2.0 [2026-12-09]

### Security

- **Please Update** - Four more fixes for reports from security researchers. (Thanks!)
- **Relay Passwords Sent Without TLS** - A Forward or Relay rule with a password and SSL turned off sent the password in the clear when the server didn't offer STARTTLS, and someone on the network path could remove that offer to get it. Rules with a password now require TLS: STARTTLS must succeed, or the send fails without sending the password. See [GHSA-w9jf-26v4-c2fv](https://github.com/ChangemakerStudios/Papercut-SMTP/security/advisories/GHSA-w9jf-26v4-c2fv). Reported by glenaster.
- **Email Subject in Invoke Process Rules** - The Subject becomes part of the message's file name, which an Invoke Process rule passes to its command as `%e`. On Linux, a Subject with quotes or `;` could run its own command when the rule ran a shell. File names now keep only letters, digits, spaces and `-_.,()` from the Subject. Invoke Process rules are off unless you turned them on. See [GHSA-7jvp-vjf8-pxmp](https://github.com/ChangemakerStudios/Papercut-SMTP/security/advisories/GHSA-7jvp-vjf8-pxmp). Reported by rexpository.
- **Linked Files in the Message Folder** - Papercut showed a symlink named `.eml` in its message folder as a message, so someone who could write to that folder could read a file only the service could, such as `rules.json`, through the web UI. Papercut now ignores links there. See [GHSA-xxf7-j73f-g6v9](https://github.com/ChangemakerStudios/Papercut-SMTP/security/advisories/GHSA-xxf7-j73f-g6v9). Reported by rezhv.
- **Saved Password Kept for a Look-Alike Server** - When a rule's server changed, the saved password was kept if the new name matched the old one ignoring case. That let a few different international domain names count as the same server. Server names are now compared in the form DNS uses. See [GHSA-x4vp-269r-8mq7](https://github.com/ChangemakerStudios/Papercut-SMTP/security/advisories/GHSA-x4vp-269r-8mq7). Reported by grapealbacore.

### Improvements

- **Skip the Delete Prompt** - Tick **Never ask for confirmation on delete** in the Delete prompt to delete selected messages straight away. Turn the prompt back on under **Options**. Delete All still always asks. (Thanks, [ischyrus](https://github.com/ischyrus)!)

### Bug Fixes

- **Update Checks Not Running** - The desktop app could go days without checking for updates on a PC that sleeps, because time asleep didn't count toward its 12-hour wait. It now checks every 4 hours by the clock, and within 10 minutes of waking once a check is due. Checking by hand while an automatic check runs no longer downloads the update twice. Fixes [#386](https://github.com/ChangemakerStudios/Papercut-SMTP/issues/386)
- **Two Windows From the Tray Icon** - Double-clicking the tray icon could open two Papercut windows. It now opens one. Fixes [#388](https://github.com/ChangemakerStudios/Papercut-SMTP/issues/388)

### Before You Update

- **Relay Rules With a Password Need TLS** - If a Forward or Relay rule sends a password to a server that doesn't offer STARTTLS, sending now fails, and the log says the server didn't set up TLS. Turn on SSL for port 465, use a server that supports STARTTLS, or remove the password if the server doesn't need one.
- **Windows Service Zip Has No Tray App** - The Windows Service download no longer includes the Service Tray Manager (`TrayNotification` folder). The desktop app now does its job: it finds an installed Papercut Service, shows its mail and gives new-mail notifications. If you start the tray app from a shortcut or at login, remove that and install the desktop app instead.

## Papercut SMTP v8.1.2 [2026-11-30]

### Security

- **Please Update** - Two more fixes found by security researchers. (Thanks!)
- **SMTP Passwords in the Log** - In 8.0.2 through 8.1.1, when a Forward or Relay rule failed to send, the service wrote the rule's saved SMTP password to its log, and the web UI's log view (`/api/logs`) showed it to anyone who could reach the web port. The log now shows the rule with the password masked. See [GHSA-rq83-x3vm-cx9g](https://github.com/ChangemakerStudios/Papercut-SMTP/security/advisories/GHSA-rq83-x3vm-cx9g). Reported by EZO Labs Security.
- **Script Links in Emails** - An email could hide a `javascript:` link from the HTML cleaner by splitting the word with a tab, and could make a remote image send it the message's address. Together these let someone who could only send mail run script in Papercut if you opened the email's HTML on its own and clicked the link. Both gaps are closed, and an email's HTML opened on its own can no longer run any script at all. See [GHSA-jhvc-47mg-qh95](https://github.com/ChangemakerStudios/Papercut-SMTP/security/advisories/GHSA-jhvc-47mg-qh95). Reported by kta1kri.

## Papercut SMTP v8.1.1 [2026-11-25]

### Security

- **Please Update** - In 8.0.0 through 8.1.0, anyone who could reach the Papercut Service's web port could add an Invoke Process rule through the API and make the service run any program on its machine. The Docker image listens on every interface by default, so this includes anyone on your network. Invoke Process rules are now off unless you set `EnableInvokeProcessRule=true` in the service's configuration, which can't be changed from the web UI or the API. See [GHSA-p66m-wwm8-j346](https://github.com/ChangemakerStudios/Papercut-SMTP/security/advisories/GHSA-p66m-wwm8-j346). Reported by EZO Labs Security. (Thanks!)
- **Port 37403 Closed** - The service no longer listens on port 37403. Only the v7 desktop app used it, and any program on the same machine could send it rule changes.
- **SMTP Passwords Not Sent Back** - The rules API no longer returns the passwords saved in Forward and Relay rules. Leave the password blank when editing to keep it. If you change the server, port, SSL or username, enter it again.

### Before You Update

- **If You Use Invoke Process Rules** - They stop running after this update until you set `EnableInvokeProcessRule=true` in `appsettings.json` or as an environment variable and restart. Only do that if the web UI can be reached from your machine alone or sits behind authentication. See [Invoke Process rules](https://www.papercut-smtp.com/service/#invoke-process-rules).

## Papercut SMTP v8.1.0 [2026-11-15]

### New Features

- **Search** - A search box at the top of the message list finds messages by any text in them: subject, sender and recipient addresses, body, link URLs and attachment names. Any 3 or more characters match inside longer words, so part of an address, a code or a token works. Press `/` to jump to it. While searching, **Select all** selects every result so you can delete them in one go. Search also works in the API (`GET /api/messages?search=...`) and the MCP `list_messages` tool. Fixes [#250](https://github.com/ChangemakerStudios/Papercut-SMTP/issues/250) (Thanks, [VenkatRamanan6](https://github.com/VenkatRamanan6), [trendy-software](https://github.com/trendy-software) and [agail](https://github.com/agail)!)
- **Read Status That Sticks** - A message stays unread until you open it, and Papercut remembers this across restarts. Before, anything older than 5 minutes showed as read. **Mark all read** is in the list header, and right-click a message to mark it read or unread. After updating, the mail already in your inbox starts out read.
- **Keyboard Shortcuts** - `j` / `k` for the next and previous message, `Del` to delete, `f` to forward, `1`-`5` for the message tabs, `/` to search, `Ctrl+,` for Options, and `?` for the full list.
- **Right-Click Menu** - Right-click a message for Open, Forward, Mark as read or unread, Copy sender address, Save as .eml and Delete. With several messages selected, it acts on all of them. In the desktop app, the browser's own menu (Back, Refresh, Print) is gone: inside an email you get Open link, Copy link and Copy, and text fields keep Cut, Copy and Paste.

### Improvements

- **Faster Message List** - The list reads from the new index instead of opening every message file, so scrolling through a large inbox no longer stalls, and more messages load at a time.
- **Search Index** - Search and read status are kept in `papercut-index.db` beside your messages (in Docker, in the `/app/Incoming` volume). It is built in the background on the first start and is rebuilt from the messages if deleted. If it can't be created, Papercut works as before.
- **Sponsor and Star Links** - The footer links to GitHub Sponsors and to starring the project. Papercut is free and built by one person, and both help.

### Bug Fixes

- **Deleted Messages Staying in the List** - Messages deleted outside the window, by a Cleanup Mail rule, another browser tab or the API, now disappear from the list straight away. If the open message was deleted, the view clears.
- **Esc Not Closing Dialogs** - Esc now closes Options, Rules, the log and the shortcuts list even when you were last clicking in a message.

## Papercut SMTP v8.0.2 [2026-11-08]

### Bug Fixes

- **Old Interface After Updating** - After an update, the desktop app or a browser could keep showing the previous version's interface for up to 10 minutes. From the next update on, the new interface loads straight away. If this update still looks like the old version, press Ctrl+F5.

## Papercut SMTP v8.0.1 [2026-11-08]

### Bug Fixes

- **Messages Stuck Loading** - Opening a message while the Headers, Body, Sections or Raw tab was selected left the pane on the loading spinner until the window was reloaded.
- **Scroll Position** - Opening another message now starts at the top instead of keeping the previous message's scroll position.

## Papercut SMTP v8.0.0 [2026-11-08]

The desktop app is rebuilt. It's now a tray app that shows the same web UI as the Papercut Service, and it runs on macOS as well as Windows. Updating from v7 is a normal in-place update: your messages, SMTP IP and port, message folders, notification setting and window size all come with you.

### Security

- **Please Update** - In 7.8.0 and earlier, any web page could call the Papercut Service's API, so a site you visited could read or delete your captured mail. Updating to 8.0.0 fixes this.

### Before You Update

- **Forwarding Rules Don't Carry Over** - v7 kept its rules in a folder that updates replace, so they're gone by the time v8 starts, unless an installed Papercut Service has a copy, which v8 imports. Papercut shows a notice once if you need to re-create them under **Rules**. From v8 on, rules survive updates.
- **Other Settings Not Carried Over** - Forward dialog settings, theme, sort order and zoom go back to their defaults.
- **If You Also Run the Windows Service** - While the Windows Service is running, the desktop app uses it instead of starting its own, and the two no longer sync settings. Mail goes to the service's own SMTP port, which defaults to 2525, not the desktop's 25. Check it under **Options**.
- **Web Pages on Other Origins Are Blocked** - Web pages on another origin can no longer call the service. If you call it from a browser app, add that origin to `CorsAllowedOrigins`. Scripts, curl and MCP clients aren't affected. Behind a reverse proxy that passes neither `Host` nor `X-Forwarded-Host`, which includes nginx by default, the web UI is a blank page until you fix the proxy or set `CorsAllowedOrigins`. Host names a website could take over are blocked too, for every caller: anything other than an IP address, `localhost`, a single-word name or a private suffix such as `.local` needs its URL in `CorsAllowedOrigins`. See [Calling the API from a web page](https://www.papercut-smtp.com/service/#calling-the-api-from-a-web-page).

### New Features

- **New Desktop App** - A tray icon with new-mail notifications and run at startup, plus a window that shows the web UI in the system's webview. It includes its own .NET runtime, and it uses a Papercut Service already running on your machine, such as in Docker, if it finds one.
- **macOS** - Papercut now runs on Apple Silicon and Intel Macs, from the menu bar. SMTP defaults to port 2525 there. This is the first macOS release, and it isn't signed yet, so the first launch needs System Settings -> Privacy & Security -> Open Anyway. Please report any problems you find.
- **Rebuilt Web UI** - The web UI is rebuilt on Angular 21 and replaces the old desktop window. It adds rules management, an Options dialog, a live service log viewer, Forward / Delete / Delete All, ctrl/shift multi-select, virtual scrolling with a message count, a sort direction toggle, read tracking, a System / Light / Dark theme, and a collapsible message list. Message HTML is rendered on the server through a MIME-aware pipeline, and emails keep their own colors in dark mode.
- **MCP Server** - The service can expose its messages to AI assistants over the Model Context Protocol. It is off by default; see [MCP](https://www.papercut-smtp.com/mcp/) in the docs.
- **Create Messages Directly** - `POST` or `PUT` to `api/messages`, or use the MCP `create_message` tool, to add a message without sending it over SMTP. The body can be markdown or HTML.
- **SMTP Rate Limiting** - Optional, configurable rate limiting for incoming SMTP messages, for testing how your app handles a throttling mail server. Addresses [#199](https://github.com/ChangemakerStudios/Papercut-SMTP/issues/199)
- **Documentation Site** - New docs at [papercut-smtp.com](https://www.papercut-smtp.com/). Fixes [#220](https://github.com/ChangemakerStudios/Papercut-SMTP/issues/220) (Thanks, [Carsak](https://github.com/Carsak)!)

### Improvements

- **Service Tray Notifications** - The Service Tray Manager now gets new-mail notifications over SignalR. It treats any reachable service as running, and Open Web UI works for services that are not registered.
- **Safer Message View** - `javascript:`, `data:` and `vbscript:` links are blocked, and links open in a new tab.
- **Bounded Memory** - Reading raw messages and MIME sections no longer loads unbounded data into memory.
- **WinGet** - Fixed the package ID and PR creation for WinGet publishing, and added ProductCode and ReleaseDate to the manifests. Relates to [#376](https://github.com/ChangemakerStudios/Papercut-SMTP/issues/376) (Thanks, [AntekOlszewski](https://github.com/AntekOlszewski)!)
- **Cleanup** - Removed the unused Electron.NET integration. Added an Apache 2.0 LICENSE file.

### Bug Fixes

- **Forwarding Rules Corrupting Messages** - Fixed messages and attachments getting corrupted when several forwarding rules matched the same message. Each rule now works on its own copy read from disk. Fixes [#379](https://github.com/ChangemakerStudios/Papercut-SMTP/issues/379) (Thanks for the report, [dpinkham6](https://github.com/dpinkham6)!)
- **Duplicate New-Message Events** - Each received message now raises one new-message event, not several.
- **Web UI Under a Path Prefix** - The web UI now loads correctly when the service runs under an `HttpPathPrefix`.
- **SMTP Rebind in the Service** - Changing the SMTP IP or port at runtime now moves the running listener. Before this fix, the old port stayed open and the new listener died.
- **Log File Access** - The log viewer opens the log file with shared access, so it no longer conflicts with the logger.

### Contributors

Special thanks to [dpinkham6](https://github.com/dpinkham6), [AntekOlszewski](https://github.com/AntekOlszewski), and [Carsak](https://github.com/Carsak) for their reports and suggestions!

Papercut SMTP is free and open source. If it saves you time, consider [sponsoring the project](https://github.com/sponsors/Jaben).
