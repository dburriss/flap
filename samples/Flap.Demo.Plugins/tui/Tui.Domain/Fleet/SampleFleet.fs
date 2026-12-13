namespace Tui.Domain

/// A fixed, made-up fleet: the same every run, so the screens, the tests and the snapshots agree.
module SampleFleet =

    let private service name region status latency version replicas owner port : Service =
        { Name = name
          Region = region
          Status = status
          LatencyMs = latency
          Version = version
          Replicas = replicas
          Owner = owner
          Port = port }

    let services: Service list =
        [ service "web" "eu-west" Healthy 42 "1.4.2" 6 "storefront" 8080
          service "api" "eu-west" Healthy 68 "2.11.0" 8 "platform" 8081
          service "auth" "eu-north" Degraded 240 "3.2.7" 3 "identity" 8443
          service "billing" "us-east" Healthy 95 "5.0.1" 4 "payments" 8090
          service "search" "us-west" Healthy 120 "0.9.14" 5 "discovery" 9200
          service "cart" "eu-west" Healthy 37 "1.18.3" 4 "storefront" 8082
          service "inventory" "us-east" Down 0 "4.3.0" 0 "logistics" 8084
          service "notify" "ap-south" Healthy 55 "1.0.9" 2 "messaging" 8085
          service "reports" "us-west" Degraded 410 "2.2.0" 2 "analytics" 8086
          service "media" "ap-south" Healthy 88 "7.1.4" 3 "content" 8087
          service "gateway" "eu-north" Healthy 21 "10.0.2" 6 "platform" 443
          service "ledger" "us-east" Healthy 73 "3.9.9" 3 "payments" 8091 ]

    /// The sample fleet as the port.
    let fleet: Fleet = { Services = fun () -> services }
