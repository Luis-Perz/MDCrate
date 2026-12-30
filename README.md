# MDCrate

A self-hosted Markdown notes app. Write and organize notes in your browser, and keep every one as a plain `.md` file on your own machine.

![MDCrate's note list, with tags in the sidebar](docs/screenshot.png)

## Features

- Notes are saved as Markdown files, so you can read or back them up without MDCrate
- Images: add photos and screenshots to a note, stored alongside your notes
- Tags, plus search across titles and descriptions
- Separate accounts, each with private notes
- An admin who can reset other users' passwords
- Works on desktop and phone screens

**Built with** ASP.NET Core, EF Core, SQLite, React and TypeScript.

## Run it locally

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download) and [Node.js](https://nodejs.org) 22.22 or newer.

**1. Choose your admin login.** This is stored outside the repo, on your machine only. Passwords need at least 10 characters, with an uppercase letter, a lowercase letter and a number.

```bash
cd Backend
dotnet user-secrets set "Notes:AdminUsername" "admin"
dotnet user-secrets set "Notes:AdminPassword" "choose-a-password"
```

**2. Start the backend.** The first run creates the database and your admin account.

```bash
dotnet run --launch-profile http
```

**3. Start the frontend** in a second terminal, from the repo root:

```bash
cd client
npm install
npm run dev
```

Open the address Vite prints, usually <http://localhost:5173>, and log in.

## Settings

Set these in `Backend/appsettings.json`, with user secrets, or as environment variables. In environment variables, replace `:` with `__`, as in `Notes__StoragePath`.

| Setting | What it does | Default |
| --- | --- | --- |
| `Notes:StoragePath` | Folder where notes are saved. The app won't start without it. | `notes` in development, otherwise not set |
| `Notes:AdminUsername` and `Notes:AdminPassword` | Used once, to create the first admin account | not set |
| `Notes:AllowRegistration` | Whether visitors can create accounts | `true` in development, otherwise `false` |
| `ConnectionStrings:DefaultConnection` | SQLite database location | `Data Source=mdcrate.db` |
| `DataProtection:KeyPath` | Folder for the keys that protect login cookies. Keep it private. | `keys` |

To back up MDCrate, stop the app and copy the notes folder and the database together. The database holds titles, tags and accounts, and the notes folder holds the text and images.

## Tests

From the repo root:

```bash
dotnet test
```

The tests run the real app against a temporary database and never touch your notes.

## Status

MDCrate is under active development. Docker support is planned. It's meant for a home network, so if you want to reach it from elsewhere, use something like [Tailscale](https://tailscale.com) rather than exposing it to the internet.

## License

[MIT](LICENSE)
