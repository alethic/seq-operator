# Kubernetes operator for Seq

## About The Project

This Seq Kubernetes Operator is responsible for managing the lifecycle of Seq resources in a Kubernetes cluster.

### Installation

```bash
helm install seq-operator oci://ghcr.io/alethic/seq-operator/seq-operator \
  --namespace seq-operator \
  --create-namespace
```

## Usage

This is an example for connecting to and bootstrapping an existing Seq instance deployed with a SEQ_FIRSTRUN_ADMINPASSWORDHASH setting.

```

apiVersion: v1
kind: Secret
metadata:
  name: seqlogin
  namespace: default
type: Opaque
stringData:
  username: "admin"
  password: "newpassword"
  firstRun: "1234"
---

apiVersion: seq.k8s.datalust.co/v1alpha1
kind: Instance
metadata:
  name: seqinstance
  namespace: default
spec:
  remote:
    endpoint: http://localhost:5341
    auth:
    - token:
        secretRef:
          name: seqtoken
    - login:
        secretRef:
          name: seqlogin
---

apiVersion: seq.k8s.datalust.co/v1alpha1
kind: ApiKey
metadata:
  name: seqtoken
  namespace: default
spec:
  instanceRef:
    name: seqinstance
  secretRef:
    name: seqtoken
  conf:
    title: ManagementKey
    permissions:
    - System
    - Project
    - Write
    - Organization
    - Read
---

```

Every reconcile writes `spec.conf` to Seq, reverting any change made in Seq itself. To give an object a starting value that may then be adjusted live, put it in `spec.init` instead. `init` has the same shape as `conf`, is merged beneath it (`conf` wins where both set a field), and is applied only when the operator creates the object. This is available on `ApiKey`, `Signal`, `RetentionPolicy` and `Alert`.

```
apiVersion: seq.k8s.datalust.co/v1alpha1
kind: ApiKey
metadata:
  name: myapp-ingest
spec:
  instanceRef:
    name: seqinstance
  conf:
    title: MyApp
    permissions:
    - Ingest
  init:
    inputSettings:
      minimumLevel: Information
```

This is an example for deploying a new Seq instance. Simply don't specify the `remote` section.

```
apiVersion: seq.k8s.datalust.co/v1alpha1
kind: Instance
metadata:
  name: seqinstance
  namespace: default
spec: {}
```

This will generate a secret for the 'admin' login, with a randomlly generated first-run password and user password. It will bring up the instance. Once up, it will authenticate as the first-run password, change the password to the real-password, then generate an ApiToken which it will use for management purposes from that point forward.
