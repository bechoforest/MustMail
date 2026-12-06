<div align="center">
    <img src="https://img.shields.io/badge/.NET-5C2D91">
    <img src="https://img.shields.io/github/languages/top/bechoforest/MustMail">
    <img src="https://img.shields.io/github/v/release/bechoforest/MustMail">
    <img src="https://qlty.sh/gh/bechoforest/projects/MustMail/maintainability.svg" alt="Maintainability" />
    <a href="https://github.com/bechoforest/mustmail/actions/workflows/run_unit_tests.yml">
    <img src="https://github.com/bechoforest/mustmail/actions/workflows/run_unit_tests.yml/badge.svg" alt="Tests">
  </a>
</div>
<br />
<div align="center">
  <a href="https://github.com/bechoforest/MustMail">
    <img src=".images/logo.png" alt="Logo" width="200" height="200">
  </a>
</div>
<h2 align="center"> MustMail </h2>
<p align="center">
    MustMail is a small SMTP server that receives emails and then sends them using Microsoft Graph.
    <br>
    <a href="https://github.com/bechoforest/MustMail/issues">Report Bug</a>
    ·
    <a href="https://github.com/bechoforest/MustMail/discussions">Request Feature</a>
    ·
    <a href="https://github.com/bechoforest/MustMail/discussions">Get Support</a>
</p>

## About

As of January 2023, Microsoft disabled basic authentication for Exchange, requiring users to switch to OAuth. While basic authentication for SMTP AUTH is still available if you have "Security defaults" turned off, this application offers a solution if you want "Security Defaults" enabled and the application you are trying to send emails from does not support SMTP AUTH using OAuth, and you cannot or do not want to use direct send.

An SMTP server and mail gateway that accepts incoming email and relays it through the Microsoft Graph API using OAuth authentication. It supports SMTP authentication, TLS encryption, message storage, and provides a web interface for managing mail.

Features:

- SMTP authentication support
- TLS encryption (STARTTLS and implicit TLS)
- Local mail storage
- Web interface for browsing messages and configuring the application, or disable it entirely to run as an SMTP-only relay
- OAuth authentication with Microsoft Graph for outbound delivery
- Restrict allowed sender or recipient addresses globally or at account level
- Send from any user or shared mailbox in your Microsoft 365 Tenant including shared mailboxes and aliases
- User and IP rate limiting
- Retry failed email deliveries with backoff
- Send delivery errors to a notification address and users (if enabled), store them in the logs, and record them for review on the admin Failed Messages page
- Optional API key-authenticated stats endpoint for basic usage metrics
- Microsoft national / sovereign cloud support (GCC High, DoD, China)
- Post-quantum TLS key exchange (X25519MLKEM768) for OpenID Connect and Microsoft Graph connections, where the OS supports it

<img src=".images/architecture.excalidraw.svg">

## Screenshots

<p align="center">
  <img src=".images/MustMail - Home.png" width=100%" />
</p>

<p align="center">
  <img src=".images/MustMail - Profile.png" width="45%" />
</p>

<p align="center">
 <img src=".images/MustMail - Admin.png" width="45%" />
  <img src=".images/MustMail - SMTP Accounts.png" width="45%" />
   <img src=".images/MustMail - Users.png" width="45%" />
    <img src=".images/MustMail - Configuration - Allowed Recipients.png" width="45%" />
</p>

- Light mode is also available 
- And application is fully responsive on mobile 
  
## Roadmap

### Current release (v0.7.0)

- Store emails without requiring the recipient to have a MustMail account
- Record rejected and failed deliveries for review on the admin Failed Messages page
- API key-authenticated stats endpoint
- Option to disable the web interface and run as an SMTP-only relay
- Microsoft national / sovereign cloud support
- Post-quantum TLS key exchange for OpenID Connect and Microsoft Graph
- Forward inline (`cid:`) images as inline attachments

### Planned

#### v0.8.x
- Start and accept mail even if Microsoft Graph is unreachable at startup
- Resend button (and bulk resend) on the admin Failed Messages page for emails with stored content

#### v0.9.x
- Store-and-forward delivery queue: accept mail as soon as it is safely stored, then deliver in the background
  - Only return a temporary (4xx) SMTP response if the email cannot be stored (e.g. disk full or database unavailable)
  - Keep retrying temporary failures (outages, timeouts, throttling) with capped backoff; fail permanent errors immediately
  - Configurable maximum queue age (`0` = retry forever)
  - Pause delivery while Microsoft Graph is down rather than retrying every message individually
  - Notify the notification address when an email has been queued for a long time, and when it finally fails
  - Queue depth and oldest-message age on the dashboard and stats API

#### v0.10.x
- Trigger webhooks when emails are received
- Expand the admin dashboard with email statistics
- Add search in the web interface

#### v0.11.x
- Add support for the Gmail Send API, subject to further research
- Support a mode that does not require Microsoft Graph or the Gmail Send API, allowing emails to be viewed only through the web interface

### Completed

#### v0.6.x
- Retry failed email deliveries with backoff
- Send delivery errors to a notification address instead of only writing them to the logs

#### v0.5.x
- Wildcard patterns (e.g. `*@example.com`) for allowed senders and recipients
- Restrict an SMTP account to specific senders or recipients

#### v0.4.x
- Support additional database types
- Support additional logging sinks (File and Syslog)
- Health check endpoint
- Create SMTP accounts from environment variables so the web interface is not required for initial setup

#### v0.3.x
- Send from aliases

## Prerequisites

- A Microsoft 365 Tenant.
- A user with appropriate admin roles (Global Administrator, Privileged Role Administrator, Application Administrator, or Cloud Application Administrator) who can grant Application `Mail.Send`, `User.Read.All` and `MailboxSettings.Read` API permissions.

| Permission           | Why it's needed                                             |
| -------------------- | ----------------------------------------------------------- |
| Mail.Send            | Send email through Microsoft Graph                          |
| User.Read.All        | Validate sender mailboxes and aliases                       |
| MailboxSettings.Read | Retrieve mailbox settings and validate mailbox availability |

- OIDC provider - e.g Keycloak (not required if the web interface is disabled, see [Web Interface](#web-interface))
- Windows only: the latest [Microsoft Visual C++ Redistributable](https://learn.microsoft.com/cpp/windows/latest-supported-vc-redist), which is needed to load libsodium (used to hash SMTP account passwords). MustMail will fail to start if libsodium cannot be loaded.

## High level setup

1. Create Azure App, see the [Azure App](#azure-app-creation) section.
2. Configure an IDP provider, see the [IDP Configuration](#idp-configuration) section.
3. Run the application, see the [Running MustMail](#running-mustmail) section.
4. First login and SMTP account creation, see the [First Run](#first-run) section.
5. Test MustMail to confirm it is working, see the [Testing](#testing) section. 
6. Use MustMail to send an email, see the [Usage](#usage) section.

## Azure App Creation

1. Go to the ['App registrations' section in Azure](https://portal.azure.com/#view/Microsoft_AAD_RegisteredApps/ApplicationsListBlade).
2. Click 'New Registration'.
3. Enter a name and leave everything else as default.
4. Navigate to 'API permissions' pane and click 'Add a permission'.
5. Choose 'Microsoft Graph', then select 'Application permissions', then find `Mail.Send` and tick it. Do the same for `User.Read.All` and `MailboxSettings.Read`. Finally, press 'Add permissions'.
6. Grant admin consent by clicking 'Grant admin consent for Tenant Name' (where Tenant Name is the name of your Microsoft 365 tenant). Hit 'Yes' at confirmation.
7. Navigate to 'Certificates & secrets' pane, choose the 'Client secrets' tab, then click 'New client secret', enter a description and set expiry to 24 months or a custom value. Copy the secret value and set the environment variable `MustMail__Graph__ClientSecret` to this value.

> [!TIP]
> Set a reminder in your calendar now for 24 months' time to renew and update this secret.

8. Copy the secret value and make note of it.

> [!IMPORTANT]
> The secret value is only displayed once.

9. Navigate to the 'Overview' pane and copy the 'Application (client) ID' and set the environment variable `MustMail__Graph__ClientId` to this value. Copy the 'Directory (tenant) ID' and set the environment variable `MustMail__Graph__TenantId` to this value

## IDP Configuration

To use MustMail you must provide an Identity provider that supports OpenID Connect (OIDC). Instructions for Keycloak and Microsoft Entra are provided but any identity provider should work. 

### Keycloak

[Keycloak](https://www.keycloak.org/) is an Open Source Identity and Access Management.This section details how to use it with MustMail.

1. Navigate to the Administration Console, click 'Clients' from the left hand side and then click 'Create client'.

2. Set name. Set the environment variable `MustMail__OpenIdConnect__ClientId` to this value.
   
   <img src=".images\keycloak-1.png">

3. Enable 'Client authentication'.
   
   <img src=".images\keycloak-2.png">

4. Set 'Root URL', 'Valid redirect URLs' and 'Web origins'. Redirect URL should be address followed by /signin-oidc
   
   <img src=".images\keycloak-3.png">

5. Once the client has been created, click 'Clients' from the left hand side, find the client, and switch to the Credentials tab. Copy the client secret. Set the environment variable `MustMail__OpenIdConnect__ClientSecret` to this value.
   
   <img src=".images\keycloak-4.png">

6. Set the environment variable `MustMail__OpenIdConnect__Authority` to this value `YOURKEYCLOAKADDRESS/realms/YOURREALMNAME/`. Replacing `YOURKEYCLOAKADDRESS` and `YOURREALMNAME` respectively. 

### Microsoft Entra ID

[Microsoft Entra ID](https://www.microsoft.com/en-gb/security/business/identity-access/microsoft-entra-id/) is a cloud-based identity and access management solution. This section details how to use it with MustMail.

> [!TIP]
> You can use the same App you created in <a href="#Azure-App-Creation" > Azure App Creation </a> section. If doing this add the Redirect URI by going to the 'Authentication (Preview)' pane, clicking 'Add redirect URI', choosing 'Web' and the using the same redirect URI format in step 2. 

1. Go to the ['App registrations' section in Azure](https://portal.azure.com/#view/Microsoft_AAD_RegisteredApps/ApplicationsListBlade).

2. Click 'New Registration'.

3. Set the app name, select web in the 'Select a platform' dropdown and set the Redirect URI. Redirect URI should be address followed by /signin-oidc.
   
   <img src=".images\entraid-1.png">

4. Navigate to the 'Certificates and secrets' pane. Change to the 'Client secrets' tab and click 'New client secret'. Set a description and expiry date and click 'Add'. Copy the secret value and set the environment variable `MustMail__OpenIdConnect__ClientSecret` to this value.
   
   <img src=".images\entraid-2.png">

> [!IMPORTANT]
> The secret value is only displayed once.

5. Navigate to the 'Token configuration' pane and click 'Add optional claim'. Chose ID and then tick the email checkbox. Finally click Add.
   
   <img src=".images\entraid-3.png">

> [!IMPORTANT]
> You will get a popup saying "Some of these claims (email) require OpenId Connect scopes to be configured through the API permissions page or by checking the box below. Learn more". **Tick the box 'Turn on the Microsoft Graph email permission (required for claims to appear in token)'.**

6. Navigate to the 'Overview' pane and copy the 'Application (client) ID'. Set the environment variable `MustMail__OpenIdConnect__ClientId` to this value.
7. Click 'Endpoints' and copy the 'Authority URL (Accounts in this organizational directory only)'. Set the environment variable `MustMail__OpenIdConnect__Authority` to this value.

### Generic

This section details for how to use an Identity provider not listed. 

The `MustMail__OpenIdConnect__Authority` environment variable should be set to base domain, MustMail will automatically perform OpenID discovery on `/.well-known/openid-configuration`

Redirect URL should be set to /signin-oidc

Client ID and Client Secret must be created in the provider and then set with the `MustMail__OpenIdConnect__ClientId` and `MustMail__OpenIdConnect__ClientSecret` environment variables.

MustMail will use the claim `name` by default to fetch the user's name, however this can be overridden with  `MustMail__OpenIdConnect__NameClaim` environment variable.

MustMail requests the `openid`, `profile` and `email` scopes. The client must be allowed to request the `email` scope, and the ID token must contain an `email` claim, as this is used to match users to the emails addressed to them.

## Running MustMail

### Docker image (recommend)

Run MustMail in a container with these simple steps.

> [!WARNING]
> MustMail stores its database, certificates, and configuration in the `Data` directory. To avoid losing data when the container is recreated, you must mount `/app/Data` to persistent storage.

> [!IMPORTANT]
> The image has moved from `ghcr.io/bxdavies/mustmail` to `ghcr.io/bechoforest/mustmail`. The old image no longer receives updates, so update your `docker run` command or compose file if you are using it.

#### Docker run

Override any environment variable below to match your setup.

```bash
docker run --name MustMail \
-e MustMail__Graph__TenantId=your-tenant-id \
-e MustMail__Graph__ClientId=your-client-id \
-e MustMail__Graph__ClientSecret=your-client-secret \
-e MustMail__OpenIdConnect__Authority=https://keycloak.example.com/realms/master/ \
-e MustMail__OpenIdConnect__ClientId=mustmail \
-e MustMail__OpenIdConnect__ClientSecret=your-oidc-client-secret \
-e MustMail__Mail__NotificationSenderAddress=servers@example.com \
-e MustMail__Mail__NotificationRecipientAddress=admin@example.com \
-v mustmail-data:/app/Data \
-p 5000:5000 \
-p 465:465 \
-p 587:587 \
-d ghcr.io/bechoforest/mustmail
```

#### Docker compose

Use Docker Compose for easier management. Fill in your values and you’re ready to go.

```yml
services:
  mustmail:
    image: ghcr.io/bechoforest/mustmail
    container_name: mustmail
    environment:
      - MustMail__Graph__TenantId=your-tenant-id
      - MustMail__Graph__ClientId=your-client-id
      - MustMail__Graph__ClientSecret=your-client-secret
      - MustMail__OpenIdConnect__Authority=https://keycloak.example.com/realms/master/
      - MustMail__OpenIdConnect__ClientId=mustmail
      - MustMail__OpenIdConnect__ClientSecret=your-oidc-client-secret
      - MustMail__Mail__NotificationSenderAddress=servers@example.com
      - MustMail__Mail__NotificationRecipientAddress=admin@example.com
    volumes:
      - ./data/mustmail:/app/Data
    ports:
      - 8080:8080
      - 465:465
      - 587:587 
    restart: unless-stopped
```

Application will start the web interface on port 5000 by default and SMTP server on 465 and 587 using TLS and authentication

### Windows

1. Download the binary release `MustMail-v0.0.0-win-x64.zip` (where 0.0.0 is the latest version) from [here](https://github.com/bechoforest/MustMail/releases/latest).
2. Extract the zip file to `C:\MustMail`.
3. Open a Command Prompt window and use the following commands to set the environment variables 
   
   ```
   setx MustMail__Graph__TenantId "your-tenant-id"
   setx MustMail__Graph__ClientId "your-client-id"
   setx MustMail__Graph__ClientSecret "your-client-secret"
   setx MustMail__OpenIdConnect__Authority "https://keycloak.example.com/realms/master/"
   setx MustMail__OpenIdConnect__ClientId "mustmail"
   setx MustMail__OpenIdConnect__ClientSecret "your-oidc-client-secret"
   setx MustMail__Certificate__Password "password"
   setx MustMail__Mail__NotificationSenderAddress "servers@example.com"
   setx MustMail__Mail__NotificationRecipientAddress "admin@example.com"
   ```


4. Install the latest [Microsoft Visual C++ Redistributable](https://learn.microsoft.com/cpp/windows/latest-supported-vc-redist) if it is not already installed. MustMail will fail to start without it.
5. Optional, to enable post-quantum TLS on Windows 11 24H2 or Windows Server 2025, run the following in PowerShell as administrator and restart. See [Post-Quantum TLS](#post-quantum-tls).

    ```powershell
    Enable-TlsEccCurve -Name X25519_MLKEM768 -Position 0
    ```

6. Launch the executable, approve the firewall prompt, and test with [SmtpTest ](https://www.softpedia.com/get/Internet/E-mail/Mail-Utilities/SmtpTest.shtml).
7. Open 'Task Scheduler'.
8. Click 'Import Task' and select the `MustMail.xml` file located at `C:\MustMail`.
9. Click 'Change User or Group'.
10. Enter your username (your folder name in C:\Users) in the textbox and click 'Check Names'. It should find your username, then click 'Ok'.
11. Click 'OK'.
12. Right-click on the task and press 'Run'.
13. Test again with [SmtpTest](https://www.softpedia.com/get/Internet/E-mail/Mail-Utilities/SmtpTest.shtml).

Application will start the web interface on port 5000 by default and SMTP server on 465 and 587 using TLS and authentication

#### Linux (untested)

1. Download the binary release `MustMail-v0.0.0-linux-x64.tar.gz` (replace `0.0.0` with the latest version) from [here](https://github.com/bechoforest/MustMail/releases/latest).
2. Extract the archive to `/opt/MustMail` (you may need sudo):
   
   ```bash
   sudo mkdir -p /opt/MustMail
   sudo tar -xzf MustMail-v0.0.0-linux-x64.tar.gz -C /opt/MustMail
   ```
3. Change to the installation directory: `cd /opt/MustMail`.
4. Make the executable runnable: `sudo chmod +x MustMail`.
5. Create a systemd service to run MustMail once at startup after the network is online:
6. Create the service file: `sudo nano /etc/systemd/system/mustmail.service`
7. Add this:
   
   ```
   [Unit]
   Description=Run MustMail once after network is online
   After=network-online.target
   Wants=network-online.target


   [Service]
   Type=simple
   WorkingDirectory=/opt/MustMail
   ExecStart=/opt/MustMail/MustMail
   Restart=always
   RestartSec=10

   Environment="MustMail__Graph__TenantId=your-tenant-id"
   Environment="MustMail__Graph__ClientId=your-client-id"
   Environment="MustMail__Graph__ClientSecret=your-client-secret"

   Environment="MustMail__OpenIdConnect__Authority=https://keycloak.example.com/realms/master/"
   Environment="MustMail__OpenIdConnect__ClientId=mustmail"
   Environment="MustMail__OpenIdConnect__ClientSecret=your-oidc-client-secret"

   Environment="MustMail__Mail__NotificationSenderAddress=servers@example.com"
   Environment="MustMail__Mail__NotificationRecipientAddress=admin@example.com"

   [Install]
   WantedBy=multi-user.target

   ```
8. Reload systemd to apply changes: `sudo systemctl daemon-reload`.
9. Enable the service so it runs once at boot: `sudo systemctl enable mustmail.service`.
10. Reboot your system or start the service manually to test: `sudo systemctl start mustmail.service`.
11. Verify it ran successfully: `sudo systemctl status mustmail.service`
12. Test with telnet following [these instructions from StackOverflow](https://stackoverflow.com/a/11988455)
13. View logs with `journalctl -u mustmail -f`

Application will start the web interface on port 5000 by default and SMTP server on 465 and 587 using TLS and authentication

## First run
> [!TIP]
> You can skip this step by setting the environment variable `MustMail__Bootstrap__SMTPAccounts=username:password|username2:password2` (Accounts are created only if they do not already exist)

Before we can use MustMail we need to login and create a SMTP account. Navigate to the web app, you should be redirect to your identity provider to login.  The first account to sign in is automatically assigned an admin role (more users can be set to admin's from the Admin page).

From the homepage (Root or /) click the 'Admin' link below your name, on the admin page (/admin) click the 'Add new SMTP account' button and set name, password and description and click 'Save'.

Now you can use the SMTP account to send an email to MustMail.

## Testing
> [!TIP]
> Test your setup with a simple SMTP test tool to make sure everything’s working before going live.

### Docker

If you want to quickly test MustMail, you can spin up a test SMTP client container. For example, try [morawskim/swaks](https://hub.docker.com/r/morawskim/swaks):

```bash
docker run --network docker_default --rm -ti morawskim/swaks  \
  --to user@examples.com \
  --from servers@examples.com \
  --server mustmail \
  --port 587 \
  --tls \
  --auth LOGIN \
  --auth-user username \
  --auth-password 'password' \
  --header "Subject: first contact"
```

- `--to` specifies the recipient email address. Replace this with the address you want the test email to be delivered to.
- `--from` specifies the sender email address. This must match a user or shared mailbox that exists in your Microsoft 365 tenant.
- `--server` specifies the hostname of the MustMail SMTP server. If you are running the test container on the same Docker network, you can usually use the container name (e.g. `mustmail`).
- `--port` specifies the SMTP port to connect to. The default submission port is `587`.
- `--tls` enables TLS for the connection. This is required when using STARTTLS on port 587.
- `--auth LOGIN` enables SMTP authentication using the `LOGIN` authentication mechanism.
- `--auth-user` specifies the username for SMTP authentication. This must match the name of an SMTP account configured in MustMail.
- `--auth-password` specifies the password for the SMTP account configured in MustMail.
- `--header "Subject:first contact"` sets the subject line for the test email.

If you’re using Docker Compose or a custom network, update `--network docker_default` to match your setup.

### Windows

If you want to quickly test MustMail on Windows, you can use SmtpTest developed by [Kab Software](www.kabsoftware.com)
<img src=".images\smtp-test-windows.png">

Download SmtpTest from [here](https://www.softpedia.com/get/Internet/E-mail/Mail-Utilities/SmtpTest.shtml), extract it, launch the executable and configure it according to the settings shown in the screenshot above and use it to test your SMTP configuration.

## Usage

Set up your application to send emails through MustMail by configuring the SMTP settings like this:

```
SMTP_HOST=localhost
SMTP_PORT=587
SMTP_FROM_EMAIL=servers@example.com
SMTP_SECURE=true
SMTP_USERNAME=test
SMTP_PASSWORD=Password
```

Names for these settings might vary depending on your app, check its documentation if you’re not sure.

If you’re running MustMail in Docker and your app is in another container on the same network, use the container name (e.g. `mustmail`) instead of `localhost` for `SMTP_HOST`.

If you are letting MustMail manage the certificate (default), it will create a self-signed certificate. Most applications will validate the certificate, so the recommended approach is to add the certificate to your system's trusted certificate store, or configure the application you are using to trust the self-signed certificate. Check your application's documentation, but something like the below may be suggested:

```
NODE_TLS_REJECT_UNAUTHORIZED=0 # Not recommended, as this disables certificate validation globally
FORCE_TRUST_SERVER_CERT=true
```

## Feature Details

### Trust From

When enabled, MustMail trusts the SMTP `From` address provided by the client. When disabled, the `From` address is derived from the SMTP transaction. 

### Footer Branding

When enabled, MustMail adds the following footer to the end of outgoing emails:
<br><br>---<p style="font-size:12px;color:#666;">Sent via self-hosted MustMail</p>

### Store Emails

When `Mail:StoreMailContent` is enabled, MustMail stores a copy of each email's content (body and attachments) in the `maildrop` folder within the `Data` directory, in addition to always keeping a record of its metadata (sender, subject, recipients, timestamp).

Two separate retention periods control how long this data is kept:

- `Mail:MailContentRetentionDays` (30 days by default) - how long the stored content (`.eml` file and attachments) is kept. Once this expires, the content is deleted but the email's metadata is kept.
- `Mail:MailRetentionDays` (1461 days / ~4 years by default) - how long the email's metadata is kept before the record is removed entirely.

### Web Interface

The web interface (login, message browsing, and the admin pages) can be disabled entirely by setting `Web:Enabled` to `false`, so MustMail runs purely as an SMTP-to-Graph relay with no HTTP login, maildrop download endpoints, or configuration UI. This also means the OpenID Connect environment variables are not required when the web interface is disabled - see [Required Environment Variables](#required-environment-variables).

> [!WARNING]
> The web interface can also be disabled from the Admin › Hosting page. Once disabled (after a restart) the Admin pages are no longer available, so to turn it back on you must set `Web:Enabled` to `true` in `appsettings.json` or with the `MustMail__Web__Enabled` environment variable.

### Failed Messages

Emails that are rejected (e.g. a disallowed sender or recipient) or that fail to send after retries are recorded and can be reviewed on the admin Failed Messages page (`/admin/failed-messages`), alongside the existing error notification email. Failed messages are subject to the same retention periods as successfully delivered ones.

### Stats API

MustMail can optionally expose a small, read-only stats endpoint (`GET /api/stats`) returning basic email counts. It is disabled by default and authenticated separately from the web interface using an API key, not the web UI's login.

The stats API is served by the web server, so it is only available when the web interface is enabled (`Web:Enabled` is `true`, the default).

To enable it, set the following environment variables. The key must be set with an environment variable: it is not saved to `appsettings.json`, and if `MustMail__Api__Key` is not set every request is rejected with `401 Unauthorized`.

```
MustMail__Api__Enabled=true
MustMail__Api__Key=your-secret-key
```

Then call the endpoint with the key as  a header named `X-Api-Key`:

```bash
curl -H "X-Api-Key: your-secret-key" https://your-mustmail-host/api/stats
```

Example response:

```json
{
  "totalEmails": 120,
  "contentStoredCount": 35,
  "failedCount": 2,
  "totalSmtpAccounts": 3,
  "uniqueRecipients": 18
}
```

### Post-Quantum TLS

MustMail can use the hybrid post-quantum key exchange X25519MLKEM768 for its outbound TLS connections to your OpenID Connect provider and Microsoft Graph. Whether it is used depends on the operating system, and MustMail logs at startup whether it is available:

- **Docker**: supported out of the box, the image is based on Ubuntu 26.04 which ships OpenSSL 3.5.
- **Linux**: requires OpenSSL 3.5 or newer.
- **Windows**: requires Windows 11 24H2 or Windows Server 2025, and the curve must be enabled by running `Enable-TlsEccCurve -Name X25519_MLKEM768 -Position 0` in PowerShell as administrator, followed by a restart.

If it is not available, MustMail logs a warning and falls back to classical key exchange.

### Allowed Senders / Allowed Recipients

You can control which email addresses are permitted to send through or receive mail from MustMail using the Admin page.

Both exact email addresses and wildcard patterns are supported. For example:

```text
alerts@example.com
*@example.com
```

## Configuration

MustMail can be configured in two ways:

1. Environment variables
2. `appsettings.json`, stored in the Data folder. By default, the Data folder is located alongside the application executable (or /app/Data when running in Docker).

Environment variables always take precedence over values set in `appsettings.json`.

For most users, it is recommended to configure the application through the Admin page. Changes made there are saved to `appsettings.json`.

A full configuration reference is provided below for advanced users.

### Using Environment Variables

Any setting in `appsettings`.json can be converted into an environment variable by replacing : with __ (two underscores).

For example, the following setting in `appsettings.json`, `Smtp:Host` becomes the environment variable: `Smtp__Host`.

### Required Environment Variables

For security reasons, the following settings must be provided using environment variables and cannot be loaded from appsettings.json:

- `MustMail__Graph__TenantId`
- `MustMail__Graph__ClientId`
- `MustMail__Graph__ClientSecret`
- `MustMail__OpenIdConnect__Authority` (required only when `Web:Enabled` is true, which is the default)
- `MustMail__OpenIdConnect__ClientId` (required only when `Web:Enabled` is true, which is the default)
- `MustMail__OpenIdConnect__ClientSecret` (required only when `Web:Enabled` is true, which is the default)
- `MustMail__Certificate__Password` (required only when MustMail__Certificate__Format is set to PFX, which is the default on Windows)
- `MustMail__Mail__NotificationSenderAddress`
- `MustMail__Mail__NotificationRecipientAddress`
- `MustMail__Api__Key` (required only when `Api:Enabled` is true; MustMail will still start without it, but every stats API request will be rejected)

MustMail will fail to start if any required environment variables are missing.

### National / Sovereign Clouds

By default MustMail connects to the Microsoft global (commercial) cloud. To use a Microsoft national cloud, set the Entra authority host and Microsoft Graph endpoint for that cloud:

| Cloud                       | `MustMail__Graph__AuthorityHost`     | `MustMail__Graph__Endpoint`               |
| --------------------------- | ------------------------------------ | ----------------------------------------- |
| Global (default)            | `https://login.microsoftonline.com/` | `https://graph.microsoft.com`             |
| US Government GCC           | `https://login.microsoftonline.com/` | `https://graph.microsoft.com`             |
| US Government GCC High (L4) | `https://login.microsoftonline.us/`  | `https://graph.microsoft.us`              |
| US Government DoD (L5)      | `https://login.microsoftonline.us/`  | `https://dod-graph.microsoft.us`          |
| China (21Vianet)            | `https://login.chinacloudapi.cn/`    | `https://microsoftgraph.chinacloudapi.cn` |

GCC tenants use the same endpoints as the global cloud, so no changes are needed. Source: [Microsoft Graph national cloud deployments](https://learn.microsoft.com/en-us/graph/deployments).

If you use Microsoft Entra ID for the web UI login, also make sure `MustMail__OpenIdConnect__Authority` points at the same cloud's authority host.

### Databases

By default MustMail uses an SQLite database stored in the Data directory. When running in Docker this directory is located at /app/Data. However if you wish you can change this path or use a completely different database. MustMail supports the following databases:

- [SQLite](https://www.nuget.org/packages/Microsoft.EntityFrameworkCore.Sqlite.Core)
- [Postgresql](https://www.nuget.org/packages/Npgsql.EntityFrameworkCore.PostgreSQL)
- [MySQL](https://www.nuget.org/packages/MySql.EntityFrameworkCore)
- [SQLServer](https://www.nuget.org/packages/Microsoft.EntityFrameworkCore.SqlServer)
- [AzureSQL](https://www.nuget.org/packages/Microsoft.EntityFrameworkCore.SqlServer)

Example connection strings are provided below, set the environment variable and MustMail will create the tables. 

```
MustMail__ConnectionStrings__Sqlite=Data Source=/path/mounted/databasename.db
MustMail__ConnectionStrings__Postgres=Host=postgresql;Port=5432;Database=mustmail;Username=mustmail;Password=password
MustMail__ConnectionStrings__MySQL=Server=mysql;Port=3306;Database=mustmail;Uid=mustmail;Pwd=password;
MustMail__ConnectionStrings__SqlServer=Server=sqlserver;Database=mustmail;User Id=mustmail;Password=password
MustMail__ConnectionStrings__AzureSql=Server=tcp:myserver.database.windows.net,1433;Database=mustmail;User ID=mustmail@myserver;Password=password;Trusted_Connection=False;Encrypt=True;
```

More configuration options are available for each connection string. For detailed examples and provider-specific settings, see [ConnectionStrings.com](https://www.connectionstrings.com) or click the relevant database link above.

### Certificate

By default, MustMail will manage and create a self-signed certificate and store it in the data folder. Setting `MustMail__Certificate__Managed=False` allows you to provide your own certificate files.

The certificate format is automatically detected based on the operating system:

* On Windows, the default format is `PFX`
* On Linux/macOS, the default format is `PEM`

You can override this with `MustMail__Certificate__Format=PEM` or `MustMail__Certificate__Format=PFX`.

PEM example:

```
MustMail__Certificate__Managed=False
MustMail__Certificate__Format=PEM
MustMail__Certificate__PEMCertPath=
MustMail__Certificate__PEMKeyPath=
```

PFX example:

```
MustMail__Certificate__Managed=False
MustMail__Certificate__Format=PFX
MustMail__Certificate__PFXPath=
```

### Logging

By default logs are written to:

- Console (all platforms)

#### Docker users can view logs with:

```bash
docker logs mustmail
```

#### Linux users:

```bash
journalctl -u mustmail
```

#### Windows users:

##### If you're just running the EXE:

When running interactively, logs are written to the console window.

##### If you're using the scheduled task:

Configure a file logging sink in Serilog.

### appsettings.json reference

```json
{
  "AllowedHosts": "*",
  "Urls": "http://localhost:5000/",
  "Graph": {
    "AuthorityHost": "https://login.microsoftonline.com/", // Change only for national/sovereign clouds
    "Endpoint": "https://graph.microsoft.com" // Change only for national/sovereign clouds
  },
  "Smtp": {
    "Host": "localhost",
    "AllowInsecure": false,
    "InsecurePort": 25,
    "ImplicitTLSPort": 465,
    "StartTLSPort": 587
  },
  "Mail": {
    "TrustFrom": true,
    "StoreMailContent": true,
    "MailContentRetentionDays": 30,
    "MailRetentionDays": 1461,
    "AllowedSenders": [],
    "AllowedRecipients": [],
    "FooterBranding": true,
    "NotificationSenderAddress": "servers@example.com",
    "NotificationRecipientAddress": "admin@example.com",
    "NotifyUsersOnError": true
  },
  "Certificate": {
    "Managed": true, // Or False
    "Format": "PFX", // Or PEM  
    "PFXPath": "/home/test/certs/MustMail.pfx", // Set this for PFX
    "PEMCertPath": "/home/test/certs/cert.pem", // Set this for PEM
    "PEMKeyPath": "/home/test/certs/key.pem", // And this for PEM as well
    "CommonName": "localhost" // Only required when Managed is true 
  },
  "Web": {
    "Enabled": true // Set to false to run as an SMTP-only relay with no web interface
  },
  "Api": {
    "Enabled": false // Set to true to expose the /api/stats endpoint, the key must be set with the MustMail__Api__Key environment variable
  },
  "Serilog": {
    "Banner": true, // Set to false to hide the startup banner and separator in the console, e.g. when console output is parsed as JSON
    "Using": [
      "Serilog.Sinks.Console",
      "Serilog.Sinks.File"
    ],
    "MinimumLevel": {
      "Default": "Debug",
      "Override": {
        "Microsoft.AspNetCore.Hosting.Diagnostics": "Information", // Request logging
        "Microsoft.EntityFrameworkCore.Database.Command": "Information" // Database command logging
      }
    },
    "WriteTo": [
      {
        "Name": "Console",
        "Args": {
          "outputTemplate": "{Timestamp:O} [{Level:u3}] ({SourceContext}) {Message:lj}{NewLine}{Exception}"
        }
      },
      {
        "Name": "File",
        "Args": {
          "path": "logs/log-.txt",
          "rollingInterval": "Day"
        }
      },
      {
        "Name": "UdpSyslog",
        "Args": {
          "outputTemplate": "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj} <s:{SourceContext}>{NewLine}{Exception}",
          "host": "syslog.host",
          "port": 12345,
          "format": "RFC5424",
          "useTls": false,
          "appName": "Application",
          "facility": "Local7"
        }
      }
    ]
  }
}
```

On first run, the application will automatically create and populate appsettings.json in the Data folder. By default, the Data folder is located alongside the application executable (or /app/Data when running in Docker) with the following defaults:

- Console logging enabled
- Managed certificates enabled and saved in the `Data` folder
- SQLite database stored in the `Data` directory
- OpenID Connect name claim set to `name`

After the first run, you can modify the appsettings.json file and the application will load the configuration. For example if you wanted to add a file logging sink you would add the sink to `Using` and add the 'Name' and 'Args' to the `WriteTo` section.  

Serilog configuration details can be found on their wiki [here](https://github.com/serilog/serilog/wiki/Configuration-Basics#minimum-level).

# 

## Contributing

Contributions are what make the open source community such an amazing place to learn, inspire, and create. Any contributions you make are **greatly appreciated**.

If you have a suggestion that would make this better, please fork the repo and create a pull request. You can also simply open an issue with the tag "enhancement".
Don't forget to give the project a star! Thanks again!

1. Fork the Project
2. Create your Feature Branch (`git checkout -b feature/AmazingFeature`)
3. Commit your Changes (`git commit -m 'Add some AmazingFeature'`)
4. Push to the Branch (`git push origin feature/AmazingFeature`)
5. Open a Pull Request

## Acknowledgments

[SmtpServer](https://github.com/cosullivan/SmtpServer) by [Cain O'Sullivan](https://github.com/cosullivan) -  an SMTP Server component written in C#

[Swaks](https://jetmore.org/john/code/swaks/) by [John Jetmore](https://jetmore.org/john/) - Swaks is a featureful, flexible, scriptable, transaction-oriented SMTP test tool

[morawskim/swaks](https://hub.docker.com/r/morawskim/swaks) & [packer-images](https://github.com/morawskim/packer-images) by [Marcin Morawski](https://morawskim.pl/) - Swaks in a docker container.

[SmptTest](https://www.kabsoftware.com/smtptest/) by [Kab Software](https://www.kabsoftware.com/) - SmtpTest is a small, 64bit Windows program that lets you easily test SMTP servers and relays

## License

Distributed under the AGPL-3.0 License. See `LICENSE.txt` for more information.

MustMail also grants an additional permission under section 7 of the AGPL, allowing it to be distributed together with Microsoft's SQL Server client libraries, which are not open source. See `LICENSE-EXCEPTION.txt` for the exact terms.

Third-party packages and their licenses are listed in `THIRD-PARTY-NOTICES.json`, with full license texts in the `licenses` folder. Regenerate them after changing packages with `dotnet msbuild MustMail.App -t:UpdateThirdPartyNotices`, which requires the [nuget-license](https://github.com/sensslen/nuget-license) .NET tool.
