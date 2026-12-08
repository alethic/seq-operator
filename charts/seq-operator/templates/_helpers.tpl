{{- define "name" -}}
{{- default .Chart.Name .Values.nameOverride | trunc 63 | trimSuffix "-" }}
{{- end }}

{{- define "fullname" -}}
{{- if .Values.fullnameOverride }}
{{- .Values.fullnameOverride | trunc 63 | trimSuffix "-" }}
{{- else }}
{{- $name := default .Chart.Name .Values.nameOverride }}
{{- if contains $name .Release.Name }}
{{- .Release.Name | trunc 63 | trimSuffix "-" }}
{{- else }}
{{- printf "%s-%s" .Release.Name $name | trunc 63 | trimSuffix "-" }}
{{- end }}
{{- end }}
{{- end }}

{{- define "chart" -}}
{{- printf "%s-%s" .Chart.Name .Chart.Version | replace "+" "_" | trunc 63 | trimSuffix "-" }}
{{- end }}

{{- define "selectorLabels" -}}
app.kubernetes.io/name: {{ include "name" . }}
app.kubernetes.io/instance: {{ .Release.Name }}
{{- end }}

{{- define "labels" -}}
helm.sh/chart: {{ include "chart" . }}
{{ include "selectorLabels" . }}
{{- if .Chart.AppVersion }}
app.kubernetes.io/version: {{ .Chart.AppVersion | quote }}
{{- end }}
app.kubernetes.io/managed-by: {{ .Release.Service }}
{{- with .Values.operator.additionalLabels }}
{{ toYaml . }}
{{- end }}
{{- end }}

{{- /*
Names of the chart's ClusterRoles. ClusterRoles are cluster-scoped, so they carry the release's full name to keep two
releases from claiming the same object.
*/}}
{{- define "operatorRoleName" -}}
{{ include "fullname" . }}-operator
{{- end }}

{{- define "editRoleName" -}}
{{ include "fullname" . }}:edit
{{- end }}

{{- define "viewRoleName" -}}
{{ include "fullname" . }}:view
{{- end }}

{{- define "matchLabels" -}}
{{ include "selectorLabels" . }}
{{- end }}

{{- /* Labels applied to the CustomResourceDefinitions shipped as templates. */}}
{{- define "crd.labels" -}}
{{ include "labels" . }}
{{- end }}

{{- /* Annotations applied to the CustomResourceDefinitions shipped as templates. */}}
{{- define "crd.annotations" -}}
{{-   if .Values.crds.keep -}}
helm.sh/resource-policy: keep
{{-   end }}
{{- end }}

{{- /*
The certificate the conversion webhook serves with, and the CA the CustomResourceDefinitions trust it by. Generated once
and kept in the <fullname>-tls Secret, so an upgrade reuses it; generated again only when that Secret is missing or
incomplete. Stored in .Values._ so every template in one render sees the same certificate.
*/}}
{{- define "selfsignedcerts" -}}
{{- /* helm upgrade --reuse-values keeps the values of the release before, which may predate the _ map */}}
{{-   if not (kindIs "map" .Values._) }}
{{-     $_ := set .Values "_" dict }}
{{-   end }}
{{-   if not .Values._.selfsignedcerts }}
{{-     $secret := default (dict "data" (dict)) (lookup "v1" "Secret" .Release.Namespace (printf "%s-tls" (include "fullname" .))) }}
{{-     $cacrt  := index ($secret.data | default (dict)) "ca.crt"  | default "" }}
{{-     $tlscrt := index ($secret.data | default (dict)) "tls.crt" | default "" }}
{{-     $tlskey := index ($secret.data | default (dict)) "tls.key" | default "" }}
{{-     if and $cacrt $tlscrt $tlskey }}
{{-       $_ := set .Values._ "selfsignedcerts" (dict "cacrt" $cacrt "tlscrt" $tlscrt "tlskey" $tlskey) }}
{{-     else }}
{{-       $service := printf "%s.%s.svc" (include "fullname" .) .Release.Namespace }}
{{-       $ca  := genCA (printf "%s-ca" (include "fullname" .)) 3650 }}
{{-       $tls := genSignedCert $service nil (list $service (printf "%s.%s" $service (.Values.clusterDomain | default "cluster.local"))) 3650 $ca }}
{{-       $_ := set .Values._ "selfsignedcerts" (dict "cacrt" ($ca.Cert | b64enc) "tlscrt" ($tls.Cert | b64enc) "tlskey" ($tls.Key | b64enc)) }}
{{-     end }}
{{-   end }}
{{- end }}
