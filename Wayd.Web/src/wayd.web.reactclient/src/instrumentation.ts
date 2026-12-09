export async function register() {
  if (process.env.NEXT_RUNTIME === 'nodejs') {
    // Checked before the import, so the heavy OTel dependencies load only when an OTLP
    // endpoint is configured.
    if (process.env.OTEL_EXPORTER_OTLP_ENDPOINT) {
      await import('./instrumentation.node')
    } else {
      console.log(
        'OpenTelemetry disabled: OTEL_EXPORTER_OTLP_ENDPOINT not configured',
      )
    }
  }
}
