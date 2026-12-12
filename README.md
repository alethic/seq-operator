# Seq Operator for Kubernetes

A Kubernetes operator for [Seq](https://datalust.co/seq). Describe Seq servers and their configuration as
Kubernetes resources, and the operator keeps the server in step with them.

It can:

- **Deploy Seq** into the cluster as a StatefulSet with persistent storage, bootstrap its admin account and
  issue itself a management API key.
- **Manage an existing Seq server**, inside or outside the cluster, given a login or an API key.
- **Configure Seq declaratively**: server settings, authentication providers, licensing, users, API keys, signals,
  retention policies, expression indexes, alerts, dashboards, SQL queries, metrics views and workspaces, and the Seq
  apps and feeds that alerts notify through.
- **Hand API keys to workloads** as Kubernetes Secrets containing the Seq endpoint and token.

> [!NOTE]
> The resources are at `v1`, and their shape is now stable. `v1alpha1` is still served, as it was released, for
> existing manifests; see [Moving to v1](#moving-to-v1).

## Installation

The operator is published as a Helm chart and container image on GitHub Container Registry.

```bash
helm install seq-operator oci://ghcr.io/alethic/seq-operator/seq-operator \
  --namespace seq-operator \
  --create-namespace
```

Without `--version`, Helm installs the latest stable release. Builds from `main` are published as prereleases
(for example `0.1.0-pre.145`); install one with `--version <version>`, or with `--devel` for the newest.

### Chart values

| value | default | description |
| --- | --- | --- |
| `operator.image.repository` | `ghcr.io/alethic/seq-operator/seq-operator-image` | Operator image. |
| `operator.image.tag` | chart `appVersion` | Operator image tag. `operator.image.digest` takes precedence if set. |
| `operator.image.digest` | none | Image digest, such as `sha256:...`. When set, the image is pulled as `repository@digest`. |
| `operator.replicaCount` | `1` | Operator pods. They elect a leader through a Lease in the release namespace; the others are hot standbys. |
| `operator.resources` | 50m CPU, 64Mi requested | Operator pod resources. |
| `options.logLevel` | `Information` | Operator log level. |
| `options.defaultImage` | `datalust/seq:latest` | Seq image used by deployed Instances that don't set `deployment.image`. |
| `options.reconciliation.interval` | `00:05:00` | Time between periodic reconciliations. |
| `options.reconciliation.retryInterval` | `00:00:30` | Time before retrying a failed reconciliation. |
| `crds.enabled` | `true` | Install and upgrade the CRDs with the chart. Set `false` to manage them yourself. |
| `crds.keep` | `true` | Annotate the CRDs with `helm.sh/resource-policy: keep` so they survive `helm uninstall`. See [Uninstalling](#uninstalling). |
| `clusterDomain` | `cluster.local` | The cluster's DNS domain, named in the conversion webhook's certificate. |

See [`values.yaml`](charts/seq-operator/values.yaml) for scheduling, security context and other pod settings.

### Permissions

The operator runs with a ClusterRole named `<full name>-operator`, bound to its service account cluster-wide. The full
name is the release name with `-seq-operator` appended, or just the release name if it already contains
`seq-operator`; so it is `seq-operator-operator` with the install command above.

The chart also adds `<full name>:edit` and `<full name>:view`, which Kubernetes aggregates into the built-in `admin`,
`edit` and `view` roles. Anyone who can edit a namespace can then create and change Seq resources in it, and anyone
who can view it can read them. Neither grants the `status` subresource, which only the operator writes.

### Uninstalling

```bash
helm uninstall seq-operator --namespace seq-operator
```

This removes the operator but, with the default `crds.keep: true`, leaves the CRDs and so every Seq resource in the
cluster where it is. Nothing is reconciled while the operator is gone; install it again and it picks them up. Use
the same release name and namespace: the kept CRDs still record the release that installed them, and Helm refuses to
take them over from another. To remove everything, delete the Seq resources first, while the operator is still running so that their finalizers
can clean up Seq, then uninstall and delete the CRDs (`kubectl delete crd -l app.kubernetes.io/instance=<release>`).

With `crds.keep: false`, `helm uninstall` deletes the CRDs, and Kubernetes deletes every resource of their kinds in
every namespace with them: every Instance, with the Seq servers the operator deployed for them, and every ApiKey,
Signal and other Seq resource. Because the operator is removed at the same time, their finalizers may never run,
leaving the resources and the CRDs stuck in `Terminating` until the finalizers are removed by hand.

## Resources

All resources are in the `seq.k8s.datalust.co/v1` API group.

| kind | short name | manages |
| --- | --- | --- |
| `Instance` | `seqinstance` | A Seq server: deployed by the operator, or an existing one it connects to. Holds server settings. |
| `ApiKey` | `seqapikey` | A Seq API key, published to a Kubernetes Secret. |
| `Signal` | `seqsignal` | A shared Seq signal. |
| `RetentionPolicy` | `seqretentionpolicy` | A Seq retention policy. |
| `Alert` | `seqalert` | A Seq alert. |
| `NuGetFeed` | `seqnugetfeed` | A NuGet feed Seq installs apps from. |
| `App` | `seqapp` | A Seq app: a package installed from a feed. |
| `AppInstance` | `seqappinstance` | A configured instance of a Seq app, such as one that sends email. |
| `Dashboard` | `seqdashboard` | A shared Seq dashboard and its charts. |
| `SqlQuery` | `seqsqlquery` | A shared, saved Seq SQL query. |
| `MetricsView` | `seqmetricsview` | A shared Seq metrics view: a saved layout of the metrics explorer. |
| `Workspace` | `seqworkspace` | A shared Seq workspace: a set of signals, queries, dashboards and metrics views. |
| `ExpressionIndex` | `seqexpressionindex` | A Seq index on an expression, to speed up searches that use it. |
| `User` | `sequser` | A Seq user account. |
| `ReferenceGrant` | `seqreferencegrant` | Lets resources in other namespaces reference resources in this one. Not a Seq object. |

Everything other than `Instance` and `ReferenceGrant` points at an Instance with `spec.instanceRef`, and puts the
settings it manages under `spec.conf`. A resource records in `status.server` which Seq server its object is on: the
endpoint of a remote Instance, or the namespace and name of a deployed one, so an Instance deleted and created again
under the same name, which keeps its data volume, is still the same server. If the resource's Instance comes to
reach a different server, because `instanceRef` names another Instance, or the Instance moves between deployed and
`remote` or to another endpoint, the resource creates or adopts its object on the new server, and leaves the one on
the old server where it is; delete that by hand if it is no longer wanted. Moving a remote Instance to another
address for the same server counts as a different server too, so kinds that cannot adopt an existing object create a
second one.

### Deploying Seq

An Instance without a `remote` section is deployed by the operator. This is the smallest one:

```yaml
apiVersion: seq.k8s.datalust.co/v1
kind: Instance
metadata:
  name: seq
  namespace: logging
spec: {}
```

The operator then:

1. Creates a Secret, `seq-operator-login`, with an `admin` username, a generated password and a separate
   generated first-run password.
2. Creates a StatefulSet running Seq with a 32Gi volume, and a Service named after the Instance. Seq is reachable
   in the cluster at `http://seq.logging.svc.cluster.local`. Inside the pod Seq listens on port 8080, named `ui`,
   and on 5341 for ingestion only; the Service's port, 80 unless `service.port` says otherwise, leads to `ui`. The
   operator builds the address from the cluster domain in its `Seq:Operator:ClusterDomain` setting (environment
   variable `Seq__Operator__ClusterDomain`), which defaults to `cluster.local`.
3. Logs in with the first-run password and changes it to the real one.
4. Creates an ApiKey, `seq-operator`, and uses that key to manage the server from then on.

The admin login is in the `seq-operator-login` Secret.

Seq's data volume, the PersistentVolumeClaim `seq-data-seq-server-0`, is kept when the Instance is deleted, and so
is the login Secret: once the claim exists it owns the Secret too, so the password lasts as long as the data it
unlocks. Recreate an Instance with the same name, after deleting it by mistake for example, and it picks up the
volume and the Secret where the last one left them. To start again with an empty Seq, delete the claim as well as
the Instance; the Secret goes with them.

If the Secret is lost while the volume is kept, the passwords generated in its place can't sign in, and the Instance
reports that the volume was set up with a different admin password. Restore the Secret, or delete the claim.

`deployment.loginSecretRef` names a login Secret of your own instead, with `username` and `password` keys and,
optionally, `firstRun`. Seq is set up on an empty volume with `firstRun` if the Secret has it, and with `password`
if not. When the login Secret changes, the operator deletes the one it generated before only if the new one holds
the same credentials, as it does when the operator creates it from the old one; otherwise the old Secret is kept,
since its password may be the only one Seq's data volume accepts.

The `deployment` section adjusts the deployment. It accepts the usual pod settings: `image`, `resources`,
`env`, `affinity`, `nodeSelector`, `tolerations`, `topologySpreadConstraints`, `imagePullSecrets`, the three
probe types, `annotations` and `labels`. It also takes `persistence`, `service` and `canonicalUri`:

```yaml
apiVersion: seq.k8s.datalust.co/v1
kind: Instance
metadata:
  name: seq
  namespace: logging
spec:
  deployment:
    image: datalust/seq:2025.2
    resources:
      requests:
        cpu: 500m
        memory: 2Gi
    persistence:
      storageClassName: fast-ssd
      capacity: 100Gi
    service:
      type: LoadBalancer
    canonicalUri: https://seq.example.com/
```

`canonicalUri` is the address people reach Seq at, which Seq uses in the links it builds, in alert notifications for
example, and to send people back after signing in with Entra ID. It defaults to the Service's address in the cluster;
set it when Seq is published at another address, through an ingress or gateway. The operator still reaches Seq at the
Service.

Pin `image` to a specific Seq version. The default, `datalust/seq:latest`, can upgrade Seq whenever the pod is
rescheduled.

`persistence.capacity` defaults to `32Gi`. Raise it later and the operator grows the data volume's claim to match,
provided its storage class sets `allowVolumeExpansion: true`; the storage driver expands the volume, in most cases
while Seq keeps running. A volume can't be shrunk: a lower capacity leaves the claim as it is, and the Instance
reports a `DataVolumeShrink` warning event. A claim the storage class won't expand is reported as `DataVolumeGrow`.
`persistence.storageClassName` applies only when the volume is created. The StatefulSet's volume claim template
keeps the values it was created with, since Kubernetes allows no change to it.

A probe given in `deployment` replaces the operator's own. Point it at the port named `ui`, or at 8080; Seq no longer
listens on 80 inside the pod.

Seq listens on unprivileged ports, but by default it still runs as root, so that a data volume created by an earlier
version, whose files root owns, stays writable. To run under the `restricted` Pod Security Standard, set
`deployment.securityContext` (the container's) and `deployment.podSecurityContext` (the pod's). Each replaces the
operator's default outright when set:

```yaml
spec:
  deployment:
    podSecurityContext:
      runAsNonRoot: true
      runAsUser: 1000
      runAsGroup: 1000
      fsGroup: 1000
      seccompProfile:
        type: RuntimeDefault
    securityContext:
      allowPrivilegeEscalation: false
      capabilities:
        drop: [ALL]
        add: [NET_BIND_SERVICE]
```

Keep `NET_BIND_SERVICE`: the Seq executable in the image carries that file capability, and the kernel refuses to start
it without it, whatever port it listens on. The `restricted` standard allows adding it.

`fsGroup` makes the data volume writable by that group. On a new volume that is all Seq needs. On an existing one,
check that the storage driver applies `fsGroup` to the files already there before switching away from root.

#### Workload identity

`deployment.labels` and `deployment.annotations` go on every object the operator creates for the Instance.
`deployment.serviceAccountAnnotations` goes on the ServiceAccount alone, and `deployment.podLabels` and
`deployment.podAnnotations` on the Seq pod alone. A pod label can't replace the labels the operator selects the pod by.

These are what workload identity implementations read: they tie the pod's ServiceAccount to an identity by an
annotation, and some pick the pods to act on by a label. Seq 2026.2 and later can sign in to Entra ID with the
federated token Azure Workload Identity gives a pod, instead of a client secret. With its webhook on the cluster:

```yaml
spec:
  deployment:
    image: datalust/seq:2026.2
    canonicalUri: https://seq.example.com/
    serviceAccountAnnotations:
      azure.workload.identity/client-id: 00000000-0000-0000-0000-000000000000
    podLabels:
      azure.workload.identity/use: "true"
  conf:
    auth:
      entra:
        tenantId: 00000000-0000-0000-0000-000000000000
        clientId: 00000000-0000-0000-0000-000000000000
        credentialType: SignedAssertionFile
```

The webhook mounts a token for the pod's ServiceAccount and sets `AZURE_FEDERATED_TOKEN_FILE` to it, and Seq sends
that token in place of the client secret, so no client key is given. The app registration needs a federated identity
credential for the ServiceAccount:

- **Issuer:** the cluster's service account issuer.
- **Subject:** `system:serviceaccount:<namespace>:<serviceAccountName>`, where the ServiceAccount is
  `<instance name>-server` unless `deployment.serviceAccountName` names another.
- **Audience:** `api://AzureADTokenExchange`.

Any other way of giving the pod a token in a file named by `AZURE_FEDERATED_TOKEN_FILE` works as well.

Labels and annotations removed from the Instance stay on the objects that already have them; the operator adds them,
and doesn't take them away.

### Connecting to an existing Seq server

Give an Instance a `remote` section to manage a server the operator didn't deploy. `remote.auth` lists the
ways to authenticate, tried in order:

- `token` reads a Secret with a `token` key holding a Seq API key.
- `login` reads a Secret with `username` and `password` keys. If the password is rejected and the Secret also
  has a `firstRun` key, the operator logs in with that instead and changes the password to `password`.

An Instance with a `remote` section only ever connects to that server. If it can't, the Instance reports the failure;
it never falls back to a Seq the operator deployed for it earlier.

Adding `remote` to an Instance the operator deployed removes the deployment's StatefulSet, Service, ServiceAccount
and the operator's ApiKey, and clears `status.deployment`. Seq's data volume (the PersistentVolumeClaim) and the
login Secret are never deleted: they hold Seq's data and the only password that opens it. Remove `remote` again
and the operator redeploys Seq on the same volume, with the same Secret. Delete the claim and the Secret yourself
once the data is no longer needed.

The `login` case bootstraps a fresh server. Start Seq with `SEQ_FIRSTRUN_ADMINPASSWORDHASH` set to the hash of
the first-run password, and let the operator create its own API key:

```yaml
apiVersion: v1
kind: Secret
metadata:
  name: seq-login
  namespace: logging
type: Opaque
stringData:
  username: admin
  password: "<the password the operator should set>"
  firstRun: "<the password Seq was first started with>"
---
apiVersion: seq.k8s.datalust.co/v1
kind: Instance
metadata:
  name: seq
  namespace: logging
spec:
  remote:
    endpoint: http://seq.example.com
    auth:
    # Prefer the API key once the ApiKey below has created it...
    - token:
        secretRef:
          name: seq-management
    # ...and fall back to the login until then.
    - login:
        secretRef:
          name: seq-login
---
apiVersion: seq.k8s.datalust.co/v1
kind: ApiKey
metadata:
  name: seq-management
  namespace: logging
spec:
  instanceRef:
    name: seq
  secretRef:
    name: seq-management
  conf:
    title: Kubernetes operator
    permissions:
    - Read
    - Write
    - Project
    - System
    - Organization
```

### Server settings

`spec.conf` on an Instance sets Seq server settings. Anything left out is not changed.

```yaml
spec:
  conf:
    instanceTitle: Production
    requireApiKeyForWritingEvents: true
    minimumFreeStorageSpace: 10737418240
    backupLocation: /data/backups
    backupsToKeep: 7
    backupUtcTimeOfDay: "02:00:00"
    license:
      secretKeyRef:
        name: seq-license
        key: license
      automaticallyRefresh: true
    auth:
      oidc:
        authority: https://login.example.com
        clientId: seq
        clientSecretRef:
          name: seq-oidc
          key: clientSecret
        scopes: [openid, profile, email]
      automaticallyProvisionAuthenticatedUsers: true
```

`auth` accepts at most one of `local`, `activeDirectory`, `entra` or `oidc`; an Instance that sets more is rejected.
An `auth` section that names none leaves Seq's authentication as it is: it never turns authentication off.
`automaticallyProvisionAuthenticatedUsers` and `scimEnabled` apply on their own. `oidc.scopes` is a list in the
spec; Seq stores it as one comma-separated string. So do the `newUser...Ids` lists, which name the roles a new user is
given and the shared signals, queries, dashboards and metrics views in their workspace. `newUserPreferences` replaces
Seq's whole map of preferences for new users.

`entra.credentialType` chooses how Seq proves who it is to Entra ID:

| `credentialType` | What Seq presents |
| --- | --- |
| `ClientSecret` | The client key, `clientKeyRef`. Seq's default |
| `SignedAssertionFile` | The token in the file `AZURE_FEDERATED_TOKEN_FILE` names, such as the one Azure Workload Identity gives a pod |
| `SignedAssertionFromManagedIdentity` | A token for the managed identity `managedIdentityClientId` names, or the system-assigned identity without it |
| `CertificateFile` | A client certificate from the Seq server's certificates folder |
| `CertificateThumbprint`, `CertificateSubject` | A client certificate from the Windows certificate store, found by `clientCertificateThumbprint` or `clientCertificateSubject` |

Only `ClientSecret` uses a client key.

`entra.credentialType` and the settings that go with it, `scimEnabled` and `useGravatar` need Seq 2026.2 or later, and
`newUserShowViewIds` Seq 2026.1 or later. An older Seq doesn't have them. The operator still manages it, and its
status leaves them out, but an Instance that sets one of them fails, naming the setting Seq doesn't have.

Give the OIDC client secret as `clientSecretRef`, and the Entra client key as `clientKeyRef`. Each is a key of a
Secret in the Instance's namespace. The plain-text `clientSecret` and `clientKey` fields still work but are
deprecated, since anyone who can read the Instance can read them; set one form or the other, not both. Either way,
the Instance's status shows `<set>` in place of the value.

Seq never returns the license text, the client secret or the client key, so the operator can't compare them with what
Seq has. It sends each one when its source changes and records a hash of the source in `status.lastAppliedHashes`.
For a Secret reference, a change means a new version of the Secret. A value changed in the Seq UI is overwritten only
when the source changes. As in a pod spec, a `secretKeyRef`, `clientSecretRef` or `clientKeyRef` is required unless it
sets `optional: true`. The Instance reports a missing Secret or key until it appears.

### API keys

An ApiKey creates a Seq API key and writes it to a Secret with two keys: `endpoint`, the Seq server's URL, and
`token`, the API key. The Secret is named by `secretRef`, or `<name>-seq-apikey` if that's omitted, and must be in
the ApiKey's namespace.

If that Secret already exists and the operator didn't create it, it's yours, and the operator never writes to it or
deletes it. It must hold a `token`, which the key is created with; Seq only shows a token when the key is created, so
one Seq generated would be lost. If `secretRef` changes to name another Secret, the operator copies the token across
and deletes the Secret it created before. When the new Secret is your own and holds a different token, the old one
is kept instead, with a warning in the operator's log, so the key's token is never lost.

```yaml
apiVersion: seq.k8s.datalust.co/v1
kind: ApiKey
metadata:
  name: orders
  namespace: orders
spec:
  instanceRef:
    name: seq
    namespace: logging
  conf:
    title: Orders service
    permissions:
    - Ingest
    inputSettings:
      minimumLevel: Information
      appliedProperties:
        Application: orders
```

A workload can then take its Seq settings straight from the Secret:

```yaml
env:
- name: SEQ_SERVER_URL
  valueFrom:
    secretKeyRef:
      name: orders-seq-apikey
      key: endpoint
- name: SEQ_API_KEY
  valueFrom:
    secretKeyRef:
      name: orders-seq-apikey
      key: token
```

Every reconcile writes `conf` to Seq, reverting any change made in Seq itself. A key's minimum level is often worth
changing live: clients that honour Seq's level control follow it, so it can be lowered to Debug while chasing a
problem and raised again, without a deployment. For that, give the starting level in `init` instead of `conf`.
`init` is applied only when the operator creates the key, and never again:

```yaml
apiVersion: seq.k8s.datalust.co/v1
kind: ApiKey
metadata:
  name: orders
  namespace: orders
spec:
  instanceRef:
    name: seq
    namespace: logging
  conf:
    title: Orders service
    permissions:
    - Ingest
  init:
    inputSettings:
      minimumLevel: Information
```

`init.inputSettings.minimumLevel` is the only field `init` accepts. Setting `minimumLevel` in both `init` and `conf`
is rejected, because `conf` would override it on every reconcile.

### Signals and retention policies

```yaml
apiVersion: seq.k8s.datalust.co/v1
kind: Signal
metadata:
  name: errors
  namespace: logging
spec:
  instanceRef:
    name: seq
  conf:
    title: Errors
    description: Events at Error level or above
    grouping: Explicit
    explicitGroupName: Levels
    filters:
    - description: Errors
      filter: "@Level in ['Error', 'Fatal']"
    columns:
    - expression: Application
---
apiVersion: seq.k8s.datalust.co/v1
kind: RetentionPolicy
metadata:
  name: thirty-days
  namespace: logging
spec:
  instanceRef:
    name: seq
  conf:
    retentionTime: "30.00:00:00"
```

`filters` and `columns` replace what Seq has when they're set; an empty list clears them. Each filter needs a
`filter`, and each column an `expression`. A filter's `description` and `descriptionIsExcluded`, if left out, are kept
from the filter Seq has with the same `filter`, wherever it sits in the list.

`isIndexSuppressed: true` tells Seq to keep no index for the signal, which saves the storage and work of maintaining
one for a signal that is rarely searched; `false` indexes it again.

`retentionTime` is a .NET `TimeSpan`, written `d.hh:mm:ss`. A policy deletes everything older than that, unless
`removedSignalExpression` limits it to the events that match. This keeps debug events for a week, where they would
otherwise be kept as long as the rest:

```yaml
apiVersion: seq.k8s.datalust.co/v1
kind: RetentionPolicy
metadata:
  name: debug-seven-days
  namespace: logging
spec:
  instanceRef:
    name: seq
  conf:
    retentionTime: "7.00:00:00"
    removedSignalExpression:
      signalRef:
        name: debug
```

`removedSignalExpression` is written as an Alert's `signalExpression` is (see [Alerts](#alerts)), and
`removedSignalExpression: {}` removes it, so that the policy applies to every event again. `dataSource` is what the
policy deletes from: `Stream`, the log events and trace spans, which is Seq's default, or `Series`, the metrics. Seq
only takes a signal expression for `Stream`, so a `Series` policy must set `removedSignalExpression: {}` if it had one,
or it reports an error. The status shows the expression in Seq's own notation, as an Alert's does.

### Apps and app instances

Seq sends alert notifications through apps: an App installs an app's NuGet package, and an AppInstance runs it with
its settings filled in, such as the addresses an email app sends to. Alerts then name AppInstances as their
notification channels.

One resource points at another with a reference: `feedRef`, `appRef`, `appInstanceRef` and `signalRef`. A reference
gives either the `name` of the resource, with a `namespace` if it is not in the referencing resource's own, or the
`id` of an object already in Seq that no resource manages, such as `id: signal-m33301`. A resource it names must
belong to the same Instance, and the referencing resource waits until it has been created in Seq.

```yaml
apiVersion: seq.k8s.datalust.co/v1
kind: App
metadata:
  name: email
  namespace: logging
spec:
  instanceRef:
    name: seq
  conf:
    packageId: Seq.App.EmailPlus
    version: 5.0.0
---
apiVersion: seq.k8s.datalust.co/v1
kind: AppInstance
metadata:
  name: ops-email
  namespace: logging
spec:
  instanceRef:
    name: seq
  conf:
    appRef:
      name: email
    title: Ops email
    settings:
    - name: From
      value: seq@example.com
    - name: To
      value: ops@example.com
    - name: Host
      value: smtp.example.com
    - name: Password
      valueFrom:
        secretKeyRef:
          name: smtp
          key: password
    invocationOverridableSettings:
    - To
```

**App.** `packageId` and `version` are required. Raising `version` updates the app, and with it every instance of
it. The package comes from Seq's nuget.org feed unless `feedRef` gives a NuGetFeed resource, or a feed already in
Seq by `id`. The package and feed can't change once the app is installed: delete the App and create it again.
The App's status lists the settings the package defines, with their types, which is where to look up what its
instances can set.

**AppInstance.** `appRef` gives the App, by resource `name` or by the `id` of an app already in Seq, such as
`hostedapp-20`; it can't change once the instance exists. `title` is required. `settings` works like a container's `env`: each entry has a
`name` and either a `value` or a `valueFrom.secretKeyRef` to a Secret in the AppInstance's namespace. When set, the
list is every setting the instance has, and anything left out is cleared. The status shows the settings Seq has.
It shows a value only where `settings` gives that same plain `value`. Every other value shows as `<set>`: one from a
Secret, a sensitive one Seq never returns, or one Seq holds that the spec doesn't give. A value Seq still holds from
a Secret the spec no longer names therefore never reaches the status.

Seq doesn't return sensitive values such as passwords, so the operator can't tell by looking whether one has
changed. Instead it records a hash of what it last sent in `status.lastAppliedHash`, made from the spec and the
versions of the Secrets it read, and sends the settings again when that changes. So an edit to a Secret an
AppInstance reads from reaches the app instance at the next reconcile.

The rest of the conf follows Seq's own names:

- `invocationOverridableSettings`: the settings an alert's notification channel may override
- `acceptDirectInvocation`: whether regular users may send events to the instance by hand, and use it as the target
  of alert notifications
- `acceptStreamedEvents`, with `streamedSignalExpression`: whether events arriving in Seq are sent to it, and
  which ones
- `suppressionTime`, a duration such as `1m`, and `eventsPerSuppressionWindow`
- `inputSettings`, for apps that bring events into Seq: `filter`, `minimumLevel` and `useServerTimestamps` as an
  ApiKey has them, and `appliedProperties`, whose values may be any JSON value rather than only text

A **NuGetFeed** adds a feed to install private packages from:

```yaml
apiVersion: seq.k8s.datalust.co/v1
kind: NuGetFeed
metadata:
  name: private
  namespace: logging
spec:
  instanceRef:
    name: seq
  conf:
    name: Private packages
    location: https://nuget.example.com/v3/index.json
    username: seq
    passwordRef:
      name: nuget-feed
      key: password
```

A NuGetFeed always creates its own feed in Seq, even when Seq already has one at the same `location`, and deleting
the NuGetFeed deletes only that feed. Seq's own nuget.org feed needs no NuGetFeed: an App given no feed installs from
it. Seq won't delete a feed an installed app still uses, so a NuGetFeed being deleted waits until no App uses its
feed. Its password works like an AppInstance's sensitive settings.

### Alerts

An Alert creates a shared Seq alert. As on the other resources, anything left out of `conf` is not changed in Seq,
and the alert starts from Seq's own defaults: one `count(*)` measurement, labelled `count`, checked every minute
against `count > 0`. Only `title` is required.

```yaml
apiVersion: seq.k8s.datalust.co/v1
kind: Alert
metadata:
  name: orders-errors
  namespace: logging
spec:
  instanceRef:
    name: seq
  conf:
    title: Orders errors
    description: More than ten errors in five minutes from the orders or payments service
    signalExpression:
      intersection:
      - signalRef:
          id: signal-m33301
      - union:
        - signalRef:
            name: orders
        - signalRef:
            name: payments
    where: Environment = 'production'
    groupBy:
    - value: Environment
    timeGrouping: 5m
    select:
    - label: count
      value: count(*)
    having: count > 10
    notificationLevel: Error
    notificationProperties:
      Team: payments
    notificationChannels:
    - appInstanceRef:
        name: ops-email
      message: Orders are failing
      includeContributingEvents: true
      includedContributingEventLimit: 5
      appSettingOverrides:
      - name: To
        value: payments@example.com
    suppressionTime: 1h
```

`signalExpression` limits the events the alert looks at. Each level sets exactly one of:

- `signalRef`: a Signal resource, or a signal already in Seq by `id`, such as `signal-m33301`, the built-in Errors
  signal
- `union`: events matching any of a list
- `intersection`: events matching all of a list

The operands of a `union` or `intersection` can themselves be a `union` or `intersection` of single signals, so an
expression can be an "and" of "or"s, as above, or an "or" of "and"s. `signalExpression: {}` means no signals.
AppInstance's `streamedSignalExpression` works the same way.

`dataSource` is what the alert's query reads: `Stream`, the log events and trace spans, which is Seq's default, or
`Series`, the metrics. `joins` adds lateral joins to its `from` clause, each a `setFunctionCall` such as
`unnest(@Resource)` and an `alias`, as a Dashboard query's do (see [Dashboards](#dashboards)). A Seq version without
them drops them. The operator still sends them on every reconcile, but the Alert then reports an error saying Seq
didn't keep them, rather than reporting success.

`notificationProperties` are attached to every notification the alert sends, for apps to route or label on. A value
can be any JSON value, not just a string: `Count: 3`, `Paging: true` or a nested object all reach Seq with their
types.

`notificationChannels` lists the app instances that receive the alert's notifications. Each gives one in
`appInstanceRef`, by AppInstance resource `name` or by the `id` of an app instance already in Seq.
`appSettingOverrides` takes the same entries as an AppInstance's `settings`, Secrets included, and only works for
settings the app instance lists in `invocationOverridableSettings`. Channels are matched to the ones Seq has by app
instance, so a channel keeps its id in Seq, and any field the spec leaves out, when other channels are added,
removed or reordered. The status shows an override's value only where some channel in the spec gives that same plain
`value`; the rest show as `<set>`.

`timeGrouping` and `suppressionTime` are durations, written the way Kubernetes writes them (Go's `time.Duration`):
`30s`, `5m`, `1h30m` or `24h`. There is no unit for days, and a bare number such as `60` is rejected rather than read
as days. Status writes them the same way, such as `5m0s`. `select`, `groupBy`, `joins`,
`notificationProperties` and `notificationChannels` replace what Seq has when they're set; an empty list clears it.
Seq trims `where`, `having` and the values and labels in `select` and `groupBy`, so the operator trims them too
before comparing them with what Seq has.
The alert's status shows it as Seq has it, with its signals written in Seq's own notation (`,` for "and", `~` for
"or").

### Dashboards

A Dashboard creates a shared Seq dashboard. As on the other resources, anything left out of `conf` is not changed
in Seq, and the dashboard starts from Seq's own defaults, with no charts. Only `title` is required.

```yaml
apiVersion: seq.k8s.datalust.co/v1
kind: Dashboard
metadata:
  name: orders
  namespace: logging
spec:
  instanceRef:
    name: seq
  conf:
    title: Orders
    protected: true
    signalExpression:
      signalRef:
        name: orders
    charts:
    - title: Requests
      displayStyle:
        widthColumns: 8
      queries:
      - measurements:
        - label: count
          value: count(*)
        displayStyle:
          type: Line
          lineFillToZeroY: true
    - title: Errors by service
      description: Errors and exceptions, by the service that raised them
      signalExpression:
        signalRef:
          id: signal-m33301
      displayStyle:
        widthColumns: 4
        heightRows: 2
      queries:
      - measurements:
        - label: errors
          value: count(*)
        where: Environment = 'production'
        groupBy:
        - Service
        having: errors > 0
        orderBy:
        - errors desc
        limit: 10
        displayStyle:
          type: Bar
          barOverlaySum: true
          palette: Reds
    - title: Metric series by service
      queries:
      - dataSource: Series
        joins:
        - setFunctionCall: unnest(@Resource)
          alias: r
        measurements:
        - label: series
          value: count(*)
        groupBy:
        - r.service.name
        displayStyle:
          type: Table
```

`signalExpression` works as it does on an Alert, and can be set on the dashboard, on a chart and on a query: each
limits the events further. `charts` lists the charts in the order Seq shows them. Each chart is matched to the one
Seq has with the same `title`, so it keeps its id in Seq, and any field the spec leaves out, when charts are added,
removed, reordered or edited in Seq. A chart whose title Seq doesn't have is new: six columns wide and one row high,
with no queries unless the spec gives them. A chart's queries are matched to that chart's queries by position
instead, and keep their ids and the fields the spec leaves out in the same way; a new query is drawn as a `Line`. A
chart therefore needs a `title`. Every measurement needs a `label` as well as a `value`, which Seq requires.

A query reads the log events and trace spans unless its `dataSource` is `Series`, Seq's metrics. `joins` adds
lateral joins to its `from` clause, each a `setFunctionCall` such as `unnest(@Resource)` and the `alias` the rest of
the query refers to its rows by; `kind` can be left out, since `Lateral` is the only kind Seq has. Seq 2025.2 and
earlier have no place for `dataSource` and `joins`: a Dashboard that sets them reports an error there rather than
rewriting the dashboard on every reconcile.

`widthColumns` is in twelfths of the dashboard's width, from 1 to 12, and `heightRows` is at least 1. A query's
`displayStyle.type` is one of `Line`, `Bar`, `Point`, `Value`, `Pie`, `Table` or `Heatmap`, and its `palette` one of
`Default`, `Reds`, `Greens`, `Blues` or `OrangePurple`. `charts`, `queries`, `joins`, `measurements`, `groupBy` and
`orderBy` replace what Seq has when they're set; an empty list clears it. An empty `where`, `having` or
`description` clears it, and `limit: 0` leaves the row limit to Seq. The dashboard's status shows it as Seq has it,
with each chart's and query's id.

### SQL queries

A SqlQuery saves a shared SQL query in Seq, where it can be run from the query editor and added to a workspace.
`title` and `sql` are required.

```yaml
apiVersion: seq.k8s.datalust.co/v1
kind: SqlQuery
metadata:
  name: errors-by-application
  namespace: logging
spec:
  instanceRef:
    name: seq
  conf:
    title: Errors by application
    description: Error count per application over the selected range
    sql: select count(*) from stream where @Level = 'Error' group by Application
```

`protected: true` stops users who aren't administrators from changing the query in Seq.

### Metrics views

A MetricsView saves a shared view of Seq's metrics explorer: which metrics are pinned, how they are grouped, and
which series are shown. Only `title` is required.

```yaml
apiVersion: seq.k8s.datalust.co/v1
kind: MetricsView
metadata:
  name: http
  namespace: logging
spec:
  instanceRef:
    name: seq
  conf:
    title: HTTP servers
    groupKeyExpressions:
    - service.name
    dimensionFilters:
    - accessor: http.response.status_code
      operator: Include
      value: 500
    - accessor: deployment.environment
      operator: Has
    pinnedMetrics:
    - metric:
        accessor: http.server.request.duration
        kind: Histogram
        unit: s
      aggregationPreference: Max
      showZero: true
```

`groupKeyExpressions` and `filters` apply to the whole view. A `dimensionFilters` entry keeps (`Include`) or drops
(`Exclude`) the series whose dimension `accessor` has `value`, or keeps those that have the dimension at all (`Has`,
which takes no value). `value` is required with `Include` and `Exclude`, and is sent as written: `500` is a number,
and `"500"` is text, for a dimension recorded as text.

Each of `pinnedMetrics` names its metric by `accessor`, with the `kind` (`Sum`, `Gauge` or `Histogram`, required)
and `unit` it is recorded with. The metric's `name` defaults to its accessor. Pinned metrics are matched to the ones
Seq has by accessor, so a pinned metric keeps any field the spec leaves out. It keeps the condition and group key
Seq works out for it as long as its `kind`, `unit`, `groupKeyExpressions` and `nonGroupingCondition` stay the same,
and Seq works them out again when any of those changes. A pinned metric can also set its own `groupKeyExpressions`,
`nonGroupingCondition`, `useLogarithmicScale`, `showZero` and `aggregationPreference` (`Total`, `Sum`, `BucketSum`,
`Min`, `Mean`, `Max` or `Percentiles`), and the `displayExpressionFilters`, `displayGroupKeyExpressions` and
`displayDimensionFilters` it is drawn with.

`groupKeyExpressions`, `filters`, `dimensionFilters` and `pinnedMetrics` replace what Seq has when they're set; an
empty list clears it. `protected` works as on a SqlQuery.

### Workspaces

A Workspace groups signals, SQL queries, dashboards and metrics views, so a team finds its own in one place in Seq.
Only `title` is required.

```yaml
apiVersion: seq.k8s.datalust.co/v1
kind: Workspace
metadata:
  name: orders
  namespace: logging
spec:
  instanceRef:
    name: seq
  conf:
    title: Orders
    description: Everything the orders team watches
    defaultSignalExpression:
      signalRef:
        name: orders
    content:
      signalRefs:
      - name: orders
      - id: signal-m33301
      sqlQueryRefs:
      - name: errors-by-application
      dashboardRefs:
      - name: orders
      metricsViewRefs:
      - name: http
```

Each entry in `content` gives a resource by `name`, or an object already in Seq by `id`. A resource in another
namespace, given with `namespace`, needs a ReferenceGrant there (see
[References across namespaces](#references-across-namespaces)). Each list replaces what the
workspace has when it's set, and an empty list clears it; a list left out is not changed. A resource the workspace
names must have been created in Seq first, so a new Workspace waits, with the reason in its status, until they are.
`defaultSignalExpression`, the signals selected when the workspace is opened, is written as an Alert's
`signalExpression` is, and `defaultSignalExpression: {}` clears it. `protected` works as on a SqlQuery.

### Expression indexes

An ExpressionIndex asks Seq to index an expression, so that searches filtering on it don't have to read every
event. `expression` is required.

```yaml
apiVersion: seq.k8s.datalust.co/v1
kind: ExpressionIndex
metadata:
  name: order-id
  namespace: logging
spec:
  instanceRef:
    name: seq
  conf:
    expression: OrderId
    description: Order lookups from the support tools
```

Seq can't change an index once it is made, so any change to `conf` replaces it: an index for a new expression is
built before the old one is removed, while a new `description` for the same expression removes the old index first,
as Seq allows only one index per expression. Seq builds a new index in the background. Seq also refuses a second
index for an expression it already indexes, so an ExpressionIndex for one of those reports an error. If the operator
stops after asking Seq for an index and before recording it, it takes that index back when it starts again.

### Users

A User creates a Seq user account. `username` is required.

```yaml
apiVersion: seq.k8s.datalust.co/v1
kind: User
metadata:
  name: alice
  namespace: logging
spec:
  instanceRef:
    name: seq
  conf:
    username: alice
    displayName: Alice Example
    emailAddress: alice@example.com
    roles:
    - User (read-only)
    passwordRef:
      name: alice-seq
      key: password
    mustChangePassword: true
```

`roles` gives each role by its title, such as `Administrator`, `User (read/write/ingest)` or `User (read-only)`, or by
its id, such as `role-ro`; the roles a user has but the list doesn't name are taken away. A role Seq doesn't have is
reported in the status, with the roles it does have.

`passwordRef` gives the password the user signs in with when Seq uses its own authentication. Seq never returns it,
so, as with an AppInstance's sensitive settings, the operator sends it when the Secret changes, and otherwise leaves
it alone, so a user can change it in Seq. `mustChangePassword` is set by Seq for a new user unless the spec says
otherwise. The operator applies it only when it creates the user and when it sends the password, since Seq clears it
once the user has changed their password. Where Seq signs users in through another provider,
`authenticationProvider` and `authenticationProviderUniqueIdentifier` link the user to their identity there.

`viewFilter` is a filter applied to everything the user searches and queries; one with an empty `filter` removes it.
`deactivated: true` stops the user signing in, ends their sessions and stops the API keys they own from working,
while keeping the account; `false` reactivates it. Deleting the User deletes the account.

A User always creates its own account, and never adopts one Seq already has with the same username. Seq's free
license allows a single user, so on a Seq without a license that allows more, a User
reports Seq's licensing error.

### Which namespaces may use an Instance

By default an Instance accepts every kind of resource from its own namespace only. To change this, set
`spec.permissions`.

`spec.permissions` is a list of entries. For each resource, the first entry whose `namespaces` matches the
resource's namespace decides what it may do. `from` is one of `Same` (the default), `All`, `Selector` or `None`.
Setting `spec.permissions` replaces the defaults entirely.

Each entry takes `apiKeys`, `alerts`, `signals` and `retentionPolicies`, each with `create` (create new objects in
Seq) and `attach` (adopt existing ones), and `nuGetFeeds`, `apps`, `appInstances`, `dashboards`, `sqlQueries`,
`metricsViews`, `workspaces`, `expressionIndexes` and `users`, each with `create` only: those resources never adopt an
object Seq already has, so there is nothing to attach to. A kind an entry leaves out may do nothing.

A namespace allowed `users` can create a user with any role, `Administrator` included, so allow it only where you
would give out administrator access. The defaults allow it from the Instance's own namespace only, as for every
kind.
`apiKeys` also controls what a key may be:

| flag | controls | when not set |
| --- | --- | --- |
| `setTitle` | setting `conf.title` | denied |
| `setIngest` | assigning `Ingest` | **allowed** |
| `setPublic` | assigning `Public` | **allowed** |
| `setRead` | assigning `Read` | denied |
| `setWrite` | assigning `Write` | denied |
| `setProject` | assigning `Project` | denied |
| `setSystem` | assigning `System` | denied |
| `setOrganization` | assigning `Organization` | denied |

`Ingest` and `Public` only let a key send events, so they're allowed unless an entry sets the flag to `false`.
Everything that reads or changes Seq has to be granted. An ApiKey asking for a permission it isn't allowed is
refused as a whole, with the reason in its status, rather than created with fewer permissions. If the key already
exists in Seq, it's left as it was.

This lets any namespace create ingest-only keys, while namespaces labelled `seq-access: read` may also create keys
that read:

```yaml
spec:
  permissions:
  - namespaces:
      from: Same
    apiKeys:
      create: true
      setTitle: true
      setRead: true
      setWrite: true
      setProject: true
      setSystem: true
      setOrganization: true
  - namespaces:
      from: Selector
      selector:
        matchLabels:
          seq-access: read
    apiKeys:
      create: true
      setTitle: true
      setRead: true
  - namespaces:
      from: All
    apiKeys:
      create: true
      setTitle: true
```

The first entry keeps the Instance's own namespace fully privileged. Without it, listing other namespaces would
take that away.

The permissions are checked on every reconcile, not only when the object is first created or adopted. If an
Instance stops permitting a namespace to create or attach a kind, that namespace's resources of that kind go to
`Ready=False` and are no longer applied to Seq, and deleting one leaves its object in Seq.

### References across namespaces

A resource can reference another: an Alert its signals and the app instances it notifies through, a Dashboard,
AppInstance or RetentionPolicy its signals, an AppInstance its App, an App its NuGetFeed, and a Workspace its
signals, SQL queries, dashboards and metrics views. A reference gives a resource by `name`, and by `namespace` if it is
in another one, or an object in Seq by `id`.

A resource may always reference one in its own namespace. To reference one in another namespace, that namespace has
to allow it with a ReferenceGrant, so the team that owns a resource decides who may use it:

```yaml
apiVersion: seq.k8s.datalust.co/v1
kind: ReferenceGrant
metadata:
  name: orders-may-use-payments
  namespace: payments            # the namespace being referenced
spec:
  from:
  - namespace: orders            # the namespace referencing
    kind: Workspace              # every kind if left out
  to:
  - kind: Signal
    name: payments               # every Signal in payments if left out
  - kind: SqlQuery
```

A ReferenceGrant and an Instance's `spec.permissions` answer different questions, and a reference into another
namespace needs both. The Instance's owner decides which namespaces may use the Seq server, and for which kinds; the
referenced namespace's owner decides who may use its resources. A grant never lets a namespace use an Instance its
permissions don't allow, and the referenced resource must be on the same Instance as the one referencing it.

A ReferenceGrant allows a reference when any entry in `from` matches the referencing resource and any entry in `to`
matches the referenced one. Kinds are written as in `kind:`, such as `Alert`, `Signal` or `AppInstance`. Only a
`kind` or `name` left out matches any; the API server refuses an empty one.

- Without a grant, the referencing resource goes to `Ready=False` with the grant it needs in its status, and is no
  longer applied to Seq; what it applied before stays. The operator checks for a grant before it looks the
  referenced resource up, so the status reads the same whether or not that resource exists.
- An `id` needs a grant too, wherever it is written, signals in signal expressions included, when the object it
  names is managed only by resources in other namespaces: the grant must cover one of those resources. Otherwise
  copying an ID out of another namespace would get around its grants. A resource manages an ID while its status
  records that ID on the same Seq server, through any Instance that reaches it, and it is not being deleted. An ID no
  resource manages, such as that of the built-in Errors signal or an object created in Seq by hand, needs none.
- The refusal of an `id` doesn't say which namespace manages it. Whether an `id` is refused at all does still tell
  the referencing namespace that some other namespace manages that object.
- A grant is checked each time the referencing resource is reconciled. Adding one takes effect on its next retry,
  within `options.reconciliation.retryInterval`; removing one, at its next reconcile, within
  `options.reconciliation.interval`.
- Creating a ReferenceGrant needs the same rights as creating any other Seq resource in its namespace: the chart's
  edit role grants both. The operator itself only reads ReferenceGrants.
- Gateway API also has a kind named `ReferenceGrant`. Where both are installed, write
  `kubectl get referencegrants.seq.k8s.datalust.co`, or the short name `seqreferencegrant`.

### Deletion

Each resource carries a finalizer, except a ReferenceGrant, which has no object in Seq. Deleting any resource other
than an Instance or a ReferenceGrant deletes the matching object in Seq: an App is uninstalled. If Seq can't be
reached, the operator keeps retrying, so a brief outage doesn't leave objects behind in Seq.

The operator also lets the resource go without deleting its object, and logs a warning, if the Instance no longer
permits the resource's namespace to use it (see above), or if `instanceRef` names a different Instance from the one
the object was created in. Deleting by ID there would remove whatever unrelated object has that ID.

If the Instance itself is gone or being deleted, the operator tries once and then lets the resource go, leaving the
object in Seq. Without the Instance it has no way to reach Seq, and holding on would leave the resource, and any
namespace being deleted with it, stuck in `Terminating`. A deployed Instance takes its Seq server with it anyway.

An Instance being deleted waits until every resource that uses it, and is itself being deleted, has finished, as
when a whole namespace is deleted. That way those resources can still remove their objects from a remote Seq.
Resources that use the Instance but aren't being deleted are not waited for. They stay in Kubernetes and their
objects stay in Seq.

## Upgrading

### References across namespaces need a ReferenceGrant

A resource could reference a resource in any namespace, given its `namespace`, or the object it manages in Seq by
`id`. An Alert could, for example, send its notifications through another team's AppInstance, and override its
settings, such as the address an email goes to. Such a reference now needs a ReferenceGrant in the referenced
namespace; see [References across namespaces](#references-across-namespaces). References within a namespace, and IDs
of objects no resource manages, are not affected.

- Before upgrading, look for references with a `namespace` other than their own, and for `id`s of objects other
  namespaces manage, in Alerts, Dashboards, AppInstances, Apps, RetentionPolicies and Workspaces, and create the
  ReferenceGrants they need. Without one, the resource goes to `Ready=False` and is no longer applied to Seq, though
  what it applied stays in Seq.
- If you manage the CRDs yourself (`crds.enabled: false`), apply the new `referencegrants` CRD before upgrading the
  operator. The operator's ClusterRole now reads ReferenceGrants, and the chart's edit and view roles include them.

### SQL queries, metrics views, workspaces, expression indexes and users

This release adds the `SqlQuery`, `MetricsView`, `Workspace`, `ExpressionIndex` and `User` kinds, and fields to
three existing kinds: `dataSource` and `removedSignalExpression` on RetentionPolicies, and `dataSource` and `joins`
on Alerts. A Signal's `isIndexSuppressed` is now written to Seq; before, it was accepted and ignored, so check any
Signal that sets it before upgrading.

- If you manage the CRDs yourself (`crds.enabled: false`), apply the new and changed CRDs before upgrading the
  operator.
- An Instance that sets `spec.permissions` must add `sqlQueries`, `metricsViews`, `workspaces`, `expressionIndexes`
  and `users` to the entries that should use them; the defaults only apply when `spec.permissions` is not set. Like
  the other permissions only `v1` has, they are lost if an Instance is written through `v1alpha1`.
- RetentionPolicies now convert between `v1` and `v1alpha1` through the conversion webhook, as Alerts and Instances
  do (see below), since `v1alpha1` has no place for the new fields. A RetentionPolicy written through `v1alpha1`
  loses them. If you manage the CRDs yourself, point the `retentionpolicys` CRD at the webhook as well, with the path
  `/convert/seq.k8s.datalust.co/retentionpolicys`.

### Chart RBAC and defaults

- The chart's ClusterRoles are now named after the release, so that two releases no longer claim the same ones:
  `seq-operator-role` becomes `<full name>-operator`, and `seq:edit` and `seq:view` become `<full name>:edit` and
  `<full name>:view` (see [Permissions](#permissions)). The operator's ClusterRoleBinding is renamed with its role, as
  a binding's role can't be changed in place. Helm replaces them on upgrade. If you bound `seq:edit` or `seq:view`
  to anyone yourself, rather than through the built-in roles they aggregate into, point those bindings at the new
  names.
- The edit and view roles list the Seq kinds by name instead of `*`, so they no longer grant their `status`
  subresources. Only the operator should write status.
- `crds.keep` now defaults to `true`, so `helm uninstall` leaves the CRDs and every Seq resource in place. See
  [Uninstalling](#uninstalling).
- The default pod anti-affinity now matches the operator's pods; before, it matched a label they don't carry, and did
  nothing. It is a preference, so it never keeps a pod from being scheduled.
- `operator.serviceAccountAnnotations` is a map, not a list, and `operator.env` entries are passed through as they
  are, so `valueFrom` now works.

### Dashboards

This release adds the `Dashboard` kind. If you manage the CRDs yourself (`crds.enabled: false`), apply the new CRD
before upgrading the operator. An Instance that sets `spec.permissions` must add `dashboards` to the entries that
should use them; the defaults only apply when `spec.permissions` is not set. Like the other permissions only `v1`
has, `dashboards` is lost if an Instance is written through `v1alpha1`.

### Apps, app instances and feeds

This release adds the `NuGetFeed`, `App` and `AppInstance` kinds. If you manage the CRDs yourself
(`crds.enabled: false`), apply the new CRDs before upgrading the operator. An Instance that sets
`spec.permissions` must add `nuGetFeeds`, `apps` and `appInstances` to the entries that should use them; the
defaults only apply when `spec.permissions` is not set.

### v1alpha1 Alerts and Instances convert through a webhook

`v1alpha1` keeps the schema it was released with. `v1` Alerts gain the whole alert definition, and `v1` Instances
gain the `nuGetFeeds`, `apps` and `appInstances` permissions, none of which `v1alpha1` has a place for. The API server
therefore converts these two kinds between versions through a conversion webhook the operator serves. The other kinds
still have identical schemas and need none. (RetentionPolicies have since gained one too; see
[SQL queries, metrics views, workspaces, expression indexes and users](#sql-queries-metrics-views-workspaces-expression-indexes-and-users).)

- Nothing changes for clients of `v1`, the operator included.
- An Alert's status shows `timeGrouping` and `suppressionTime` as durations such as `5m0s` through `v1`, and as
  before, such as `00:05:00`, through `v1alpha1`.
- A `v1alpha1` client sees only the fields `v1alpha1` has. Writing an Alert or Instance through `v1alpha1` replaces
  it with what `v1alpha1` can hold, so the fields only `v1` has are lost: the new Alert settings, and the `nuGetFeeds`,
  `apps` and `appInstances` permissions. Move a manifest to `v1` before you use any of them, and from then on write
  it only through `v1`.
- Requests for Alerts and Instances through `v1alpha1`, and reads of any of their objects still stored as `v1alpha1`,
  need the operator to be running; while it's down they fail. Objects are stored as `v1` once they're written, which
  the operator does when it updates their status.
- The chart adds a Service named after the release's full name (`seq-operator` with the install command above) and a
  `<full name>-tls` Secret holding a self-signed certificate, and the operator now listens for HTTPS on port 8443.
  The certificate is generated on install and reused on upgrade, and its CA is written into the two CRDs. Tools that
  render the chart without a cluster, as `helm template` does, generate a new certificate on every render, which
  restarts the operator but works.
- If you manage the CRDs yourself (`crds.enabled: false`), point the `alerts` and `instances` CRDs at that Service:

  ```yaml
  spec:
    conversion:
      strategy: Webhook
      webhook:
        conversionReviewVersions: [v1]
        clientConfig:
          service:
            name: <full name>
            namespace: <release namespace>
            path: /convert/seq.k8s.datalust.co/alerts   # /convert/seq.k8s.datalust.co/instances for Instances
            port: 443
          caBundle: <ca.crt from the <full name>-tls Secret>
  ```

### Moving to v1

The resources are now at `seq.k8s.datalust.co/v1`. `v1` has exactly the same schema as `v1alpha1`, so nothing about
a resource changes except its `apiVersion`:

- Both versions are served. Existing `v1alpha1` manifests keep working, and every object can be read and written
  through either version. The Kubernetes API server converts between them itself; there is no conversion webhook.
  (Alerts and Instances have since gained one; see
  [v1alpha1 Alerts and Instances convert through a webhook](#v1alpha1-alerts-and-instances-convert-through-a-webhook).)
- `v1` is the storage version. Objects are stored as `v1` the next time they are written. Objects stored before
  stay as `v1alpha1` until then, which is harmless.
- `v1alpha1` is deprecated. `kubectl` prints a warning whenever it's used. Change `apiVersion` in your manifests to
  `seq.k8s.datalust.co/v1` at your convenience.

Before `v1alpha1` can ever be removed, every object still stored as `v1alpha1` will have to be rewritten as `v1`,
for example with `kubectl get <kind> -A -o yaml | kubectl replace -f -`, so that the CRDs can stop listing it
among their stored versions.

### ApiKey permission flags are enforced

Earlier versions accepted the `apiKeys.set*` flags but never checked them, so any namespace allowed to create
ApiKeys could assign any Seq permission. They're now enforced as described in
[Which namespaces may use an Instance](#which-namespaces-may-use-an-instance).

Before upgrading, find ApiKeys that ask for more than `Ingest` or `Public` from outside their Instance's namespace,
and grant what they need in the Instance's `spec.permissions`. Otherwise they will be refused from then on. Their
keys in Seq keep working; they just stop being updated. Instances without `spec.permissions` are unaffected.

### Secret references must stay in their own namespace

A Secret reference with a `namespace` other than the resource's own is now refused. This covers an Instance's
`remote.auth[].login.secretRef` and `remote.auth[].token.secretRef`, and an ApiKey's `secretRef`. Previously the
operator followed them using its cluster-wide access. Copy any such Secret into the resource's namespace before
upgrading.

### SSO secrets move to Secrets

Earlier versions copied the OIDC client secret and Entra client key into each Instance's status, where anyone with
the view role could read them. Status now shows `<set>` instead, and existing statuses are rewritten on the next
reconcile. To take the secret out of the spec too, move it into a Secret and replace `clientSecret` with
`clientSecretRef` (or `clientKey` with `clientKeyRef`). Remove the plain-text field when you do: setting both is
refused.

### Adopting the CustomResourceDefinitions (one time)

The chart installs its CRDs as ordinary templates, so `helm upgrade` keeps them up to date. Releases installed
before this change own their CRDs outside of Helm, and the first upgrade fails with:

```
Error: UPGRADE FAILED: rendered manifests contain a resource that already exists.
Unable to continue with update: CustomResourceDefinition "instances.seq.k8s.datalust.co" ...
invalid ownership metadata
```

Hand the existing CRDs to the release once, before upgrading:

```bash
RELEASE=seq-operator
NAMESPACE=seq-operator

for c in alerts apikeys instances retentionpolicys signals; do
  kubectl annotate crd "$c.seq.k8s.datalust.co" \
    "meta.helm.sh/release-name=$RELEASE" \
    "meta.helm.sh/release-namespace=$NAMESPACE" --overwrite
  kubectl label crd "$c.seq.k8s.datalust.co" \
    app.kubernetes.io/managed-by=Helm --overwrite
done
```

Helm 4 applies resources server side, so the first upgrade after this also needs `--force-conflicts`, to take over
the fields `kubectl apply` set on the CRDs. Fresh installs don't need this.

## Limitations

- **Persistence** (`deployment.persistence`) can't be changed once an Instance is deployed, since Kubernetes
  doesn't allow a StatefulSet's volume claims to change.
- **Namespace selectors** support `matchLabels` but not `matchExpressions`.
- **Restricting the operator to one namespace** is not supported yet; it always watches the whole cluster. The
  chart's `options.namespace` swaps the ClusterRoleBinding for a RoleBinding, which leaves the operator without the
  cluster-wide access it still needs, so leave it unset.

## Building

Requires the .NET 10 SDK and Helm.

```bash
dotnet tool restore
dotnet msbuild Alethic.Seq.Operator.dist.msbuildproj
```

This builds the operator, generates the CRDs and writes the container image, Helm chart and tests to `dist/`.
Run the tests with:

```bash
dotnet exec dist/tests/Alethic.Seq.Operator.Tests/net10.0/Alethic.Seq.Operator.Tests.dll
```

## Releasing

Versions come from [GitVersion](https://gitversion.net), configured in [`GitVersion.yml`](GitVersion.yml); no
version is written anywhere in the source. Every push to `main` builds and publishes a prerelease, such as
`0.1.0-pre.145`, to GitHub Container Registry.

To release a stable version, create a GitHub Release on `main` with a new tag named for the version, such as
`0.1.0`. GitVersion takes the version from the tag. The workflow then attaches the image and chart to the
release and pushes both to the registry. Prereleases that follow carry the next patch version. To bump the minor
or major version instead, include `+semver: minor` or `+semver: major` in a commit message.

## License

[MIT](LICENSE)
