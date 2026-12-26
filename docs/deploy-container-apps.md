# Release a VibeCast lab to Azure Container Apps

The [local checks](../README.md) need no Azure subscription. This guide provisions **billable services** in public Azure. Read the entire guide first. Only use a dedicated exercise subscription with synthetic documents, accounts and prompts.

The release uses one operator, one new hosting group, one existing AI services group and a single subscription and tenant. **Production** selects the hosted .NET configuration. This lab has a single application replica, public service endpoints with access controls and a non-durable worker queue. It has no high availability or tested disaster recovery. Do not use it for customer traffic.

## Prepare the inputs

1. Review [costs](https://azure.microsoft.com/pricing/calculator/) in the intended region. Include the NAT gateway, its public IPv4 address, container registry, Container Apps replica, PostgreSQL server and backup, storage, Key Vault, Log Analytics, Application Insights, Search and model traffic. Set a budget alert. An alert does not stop spend.
2. Verify regional availability, quotas and provider registration for Microsoft.App, Microsoft.ContainerRegistry, Microsoft.ManagedIdentity, Microsoft.Storage, Microsoft.Network, Microsoft.DBforPostgreSQL, Microsoft.KeyVault, Microsoft.Insights and Microsoft.OperationalInsights. Use a label you have never used before. Check that the isolated address space 10.44.0.0/16 is suitable. The fixed gateway address supplies PostgreSQL with a single app egress address. It does not make the database private.
3. The operator needs subscription deployment and resource group creation rights, permissions to create the resources, set the PostgreSQL Microsoft Entra administrator, assign the identity and grant the [specified roles](../infra/Set-ReleaseGrants.ps1) at their exact scopes. Contributor alone cannot assign roles. Use an approved lab operator or have the access administrator review and apply the grants. The operator is a signed-in Entra user. The web identity must never be the database administrator.
4. In the existing AI group, check your Azure OpenAI chat and image deployments, Speech and Content Understanding resources, the private knowledge container, the existing Foundry IQ service, indexer, knowledge source, base and source path field. Use only an isolated development collection. The indexer and retrieval model retain their own permissions. Check firewall access from the new workload and ensure role-based access is enabled for search. For Speech, use a resource-specific subdomain that supports Microsoft Entra ID. Check [the custom domain implications](https://learn.microsoft.com/azure/ai-services/speech-service/how-to-configure-azure-ad-auth) before changing an existing resource.
5. Use PowerShell 7.2+, a current Azure CLI with Bicep and Container Apps support, Git, .NET 10, a Linux/amd64 Docker engine and psql 16+ with current system certificate roots. Check outbound TCP 5432 and HTTPS from your machine. Use the same interactive operator and an unshared egress IPv4 for the entire lab. Avoid shell tracing and token capture.

From the solution directory, run the local checks first. Then make a local copy of the [input example](../infra/lab.example.psd1). Replace the sample values in the copy. Supply your operator’s public IPv4 address without a mask. The script builds the /32 rule. Give each AI resource name and its own resource endpoint. Use the Azure OpenAI resource URL for FoundryEndpoint, with a trailing slash and no project path. Set SourcePathField to the indexed field verified in Chapter 11. Do not add API keys, client secrets, access tokens or database passwords.

```powershell
Copy-Item ./infra/lab.example.psd1 ./infra/lab.local.psd1
# Edit the copy before proceeding.
$s = Import-PowerShellDataFile ./infra/lab.local.psd1
az login --tenant $s.Tenant --output none
az account show --subscription $s.Subscription --query '{id:id,tenant:tenantId,name:name}'
az bicep version
psql --version
$run = './infra/Release.ps1'
```

The scripts pass the subscription explicitly and check the signed-in user. Use Azure public cloud and the ordinary registry permission mode in this template. These examples assume the standard public service DNS suffixes. The release commands below are separate steps. Stop after any failure. Do not advance on a warning about missing access or an unexpected target.

## Preview and provision the empty group

```powershell
& $run -Step Preview
# Only after checking the proposed resources, scope, region and price.
& $run -Step Provision
$v = & $run -Step Outputs
$v.groupName
$v.egressIp
```

Preview and Provision require an unused group name. The linked [parameter file](../infra/main.prod.bicepparam) reads the label, location, administrator ID and username supplied by the script. If a deployment was interrupted, check the subscription deployment named vc-<label> and inspect any existing resources before deciding what to retain. A second Provision call intentionally stops if the group exists. A partial deployment can incur charges.

## Assign permissions and prepare the database

```powershell
& $run -Step PlanGrants | Format-List
# Check every ID and scope first.
& $run -Step Grant
```

The dedicated identity gets ten assignments. The operator gets AcrPush. The script skips matching direct grants. Confirm the [registry permits ARM audience tokens](https://learn.microsoft.com/azure/container-apps/managed-identity-image-pull). Review the five grants on existing services separately. Allow time for role propagation. Do not solve a 403 by elevating the application to Contributor.

Inspect the migration SQL produced by the local database rehearsal. Confirm the database is new, review the policy seed and grants, and retain a backup before any subsequent change. Do not treat a rerunnable SQL script as a data migration or rollback. Use the SHA-256 value of the actual file you reviewed.

```powershell
Get-Content ./artifacts/schema.sql
$hash = (Get-FileHash ./artifacts/schema.sql -Algorithm SHA256).Hash
& $run -Step Database -SchemaHash $hash
```

The database step temporarily admits the operator’s IP, passes a short-lived Entra token to psql and removes its temporary rule in a finally block. It uses verify-full with the system trust store. Check the server firewall after any interruption. Only the VibeCastNat rule should remain after a successful lab setup. The administrator maps the identity in postgres, then applies the schema, default format policy and explicit runtime grants in vibecast. Account, episode and media data are not imported. If the identity was recreated, verify its object ID and database role mapping before reconciling it.

## Publish the reviewed image and start a revision

```powershell
# The local image must be the build from the tested Git commit on this machine.
$digest = & $run -Step Publish
$digest
& $run -Step PreviewApp -Digest $digest
$fqdn = & $run -Step DeployApp -Digest $digest
Invoke-WebRequest "https://$fqdn/health" -MaximumRedirection 0
```

Record the Git SHA, registry digest, configuration revision and schema version for rollback. The app uses a verified image reference by digest. PreviewApp limits the displayed changes to resource IDs. Review the source and parameter values as well. Never save a full deployment response. The template reads the Application Insights connection string as a Container Apps secret. Local ingestion credentials are disabled.

The default release keeps registration closed. Check /Account/Register for 404. An external ingress restriction admits only the specified operator IP. That address can represent multiple people on a shared network. Use the optional window below only on a dedicated network you control. The email allowlist does not verify mailbox ownership. Use your organization’s identity process instead for a shared service.

```powershell
& $run -Step PreviewApp -Digest $digest -Onboard
& $run -Step DeployApp -Digest $digest -Onboard
# Register the synthetic editor@example.test account with a unique lab password now.
& $run -Step PreviewApp -Digest $digest
& $run -Step DeployApp -Digest $digest
```

Confirm registration returns 404 again. Verify the active image and revision in the portal. Check /alive and /health with redirects disabled. Sign in and create an episode. Save the workspace address. Generate a concept and read it against the objective. Upload a synthetic document and download it again. Try an invalid PDF and a signed-out media request. Check that the protected key ring and media use different containers. Review authorization and key-wrapping diagnostics without displaying the key material.

For the retrieval check, approve a synthetic file, wait for a successful indexer run and select only that file. Generate an article, compare a quoted detail with the original and open the evidence link. Inspect blog.generate and blog.retrieve under the same operation in Application Insights. Allow for sampling and ingestion delays. Verify that the prompt, credentials and private text are absent. Test speech, document analysis and artwork separately if you intend to enable them. These calls can incur charges.

## Restore or remove the lab

For a failed update in single revision mode, check which revision still serves traffic. Inspect the last known-good digest and the configuration and schema it requires. With the compatible release scripts and inputs, run PreviewApp and DeployApp again for that digest with registration closed. Verify the saved episode, link and login again. Never assume an older image reverses a database change or reinstates a disabled key. Preserve old key versions and the shared ring while any protected data depends on them.

While the application still has access, withdraw the synthetic knowledge copies and check the index for stale passages. Keep the reviewed settings and deployment record available. Review the external grants for the dedicated identity. Remove only those five direct assignments while the identity and outputs still exist. In a shared environment coordinate with the owner first. If provisioning failed early, check for partial resources in the portal.

```powershell
& $run -Step PlanGrants | Where-Object External | Format-List
& $run -Step RemoveExternalGrants
az resource list --subscription $s.Subscription --resource-group $v.groupName --output table
```

In the portal verify the subscription, resource group, label, contents and backups. Delete only this new hosting group if everything in it is disposable. Confirm completion. The existing AI group survives. Remove any temporary access rules you added to existing services. Check costs again after usage has posted. A soft-deleted vault with purge protection can reserve its name after group deletion.
