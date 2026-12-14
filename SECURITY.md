# Security

AgentDesk is a portfolio project meant to run **locally** (single user, no login).
Do not expose the API to the internet as it is: it has no authentication by design.

## Reporting a vulnerability

Please use GitHub's **private vulnerability reporting** on this repository
(Security tab → *Report a vulnerability*) rather than a public issue.
Include the steps to reproduce and the impact you expect.

## Design notes

- API keys are never in source: .NET User Secrets locally, the `Anthropic__ApiKey`
  environment variable elsewhere. Only the backend calls Claude.
- The AI can only **propose** changes; the user applies them with an explicit approval,
  and every change to a work item is audit-logged.
- The API only answers requests addressed to `localhost` (`AllowedHosts`), which blocks
  DNS-rebinding pages, and its CORS policy allows only the configured frontend origin.
- State-changing endpoints require a JSON body, so a cross-site HTML form can't call them.
- The frontend can't be framed (`frame-ancestors 'none'`), so approvals can't be clickjacked.

See the *Security model* section of the [README](README.md) for the AI-specific controls.
