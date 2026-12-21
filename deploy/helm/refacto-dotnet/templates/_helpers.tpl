{{- define "refacto-dotnet.name" -}}
{{- .Release.Name | trunc 63 | trimSuffix "-" -}}
{{- end -}}

{{- define "refacto-dotnet.labels" -}}
app.kubernetes.io/name: refacto-dotnet
app.kubernetes.io/instance: {{ .Release.Name }}
app.kubernetes.io/version: {{ .Chart.AppVersion | quote }}
{{- end -}}

{{- define "refacto-dotnet.selectorLabels" -}}
app.kubernetes.io/name: refacto-dotnet
app.kubernetes.io/instance: {{ .Release.Name }}
{{- end -}}
