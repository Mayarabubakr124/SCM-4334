# SCM-4334: Training Enrolment Microservices

Assignment number: 4334. Project: Training (enrolment and seat capacity).

## Services

| Service | Port | Interfaces |
|---|---|---|
| Enrolment (Service A) | 8080 | REST `/api/enrolments`, SOAP `/soap/availability`, WebSocket `/ws`, Swagger `/swagger`, `/health` |
| Seat capacity (Service B) | 8081 | gRPC, contract in `protos/capacity.proto` |

Service A calls Service B over gRPC for every capacity read or change. Data is kept in memory, one replica per service. `POST /api/admin/reset` restores the starting state in both services.

## Configuration (`assignment-config.json`)

- Capacities: 4334-R1 = 4354, 4334-R2 = 4359, 4334-R3 = 4364
- At most 5 seats per enrolment
- One active enrolment per team per course
- Namespace `scm-4334`, images `scm-4334-enrolment:1.0.0` and `scm-4334-capacity:1.0.0`

## REST API

| Method and path | Role | Result |
|---|---|---|
| POST /api/enrolments | user or admin | 201, 400, 404, 409, 503 |
| GET /api/enrolments/{id} | user or admin | 200, 404 |
| PUT /api/enrolments/{id} | admin | 200, 400, 404, 409, 503 |
| DELETE /api/enrolments/{id} | admin | 204, 404, 409, 503 |
| POST /api/admin/reset | admin | 204, 503 |

Cancelling releases the seats in Service B exactly once; a second release is rejected. The full specification is `docs/openapi.json` (also served at `/swagger`).

## Security

REST and WebSocket need a JWT (issuer `scm-4334-issuer`, audience `scm-4334-api`). PUT, DELETE and reset need the `admin` role. Missing or invalid tokens return 401, and a valid non-admin token returns 403. The signing key comes from the `JWT_SIGNING_KEY` environment variable (at least 32 characters) and is never stored in the repo. In Kubernetes it comes from a Secret.

Token generation (use the same key as the service):

```
dotnet run --project tools/TokenGen -- admin | tail -n 1
```

Modes: `user`, `admin`, and the invalid ones `expired`, `wrongkey`, `wrongaud`, `wrongissuer`.

## Run locally (Git Bash)

```
# use the same key in every terminal
[ -f ~/jwt-key.txt ] || openssl rand -hex 32 > ~/jwt-key.txt
export JWT_SIGNING_KEY=$(tr -d "\r\n" < ~/jwt-key.txt)
dotnet run --project src/Capacity.Service &
dotnet run --project src/Enrolment.Service --urls http://localhost:8080
```

## SOAP

The WSDL is `docs/availability.wsdl` (also at `http://localhost:8080/soap/availability?singleWsdl`). Example requests are in `tests/scripts/`:

```
curl -s http://localhost:8080/soap/availability \
  -H "Content-Type: text/xml; charset=utf-8" \
  -H 'SOAPAction: "http://scm-4334/availability/IAvailabilityService/GetAvailability"' \
  -d @tests/scripts/soap-getavailability.xml
```

An unknown course (`soap-unknown-course.xml`) returns a SOAP Fault.

## WebSocket

Connect to `ws://localhost:8080/ws` with an `Authorization: Bearer <token>` header and send `{"action":"subscribe","courseId":"4334-R1"}`. After each REST create, update or cancel for that course, the server pushes `enrolment.created`, `enrolment.updated` or `enrolment.cancelled` with `enrolmentId`, `teamId`, `courseId`, `seats`, `status`, `remaining` and `timestamp`.

```
export WS_TOKEN=$(dotnet run --project tools/TokenGen -- user | tail -n 1)
dotnet run --project tools/WsClient -- 4334-R1
```

## Tests

```
dotnet test            # unit and API tests (capacity service is faked, no services needed)
bash ci/test-security.sh   # security checks against running services
bash ci/pipeline.sh    # test, build, load images and deploy to the kind cluster
```

## Docker

```
docker build -f src/Capacity.Service/Dockerfile -t scm-4334-capacity:1.0.0 .
docker build -f src/Enrolment.Service/Dockerfile -t scm-4334-enrolment:1.0.0 .
docker network create scm-4334-net
docker run -d --name capacity --network scm-4334-net scm-4334-capacity:1.0.0
docker run -d --name enrolment --network scm-4334-net -p 8080:8080 -e CAPACITY_URL=http://capacity:8081 -e JWT_SIGNING_KEY="$JWT_SIGNING_KEY" scm-4334-enrolment:1.0.0
```

## Kubernetes (kind)

```
kind create cluster --name scm-4334
kind load docker-image scm-4334-capacity:1.0.0 scm-4334-enrolment:1.0.0 --name scm-4334
kubectl create namespace scm-4334
kubectl -n scm-4334 create secret generic jwt-secret --from-literal=JWT_SIGNING_KEY="$JWT_SIGNING_KEY"
kubectl apply -f k8s/
kubectl -n scm-4334 port-forward deployment/enrolment 8080:8080
```

The Secret is created at run time and is not part of the repo.

## Documents and evidence

- `docs/openapi.json`: OpenAPI specification
- `docs/availability.wsdl`: SOAP WSDL
- `protos/capacity.proto`: gRPC contract

Logs in `docs/evidence/`:

| File | Shows |
|---|---|
| `rest-grpc.log` | REST calls and the gRPC reservations behind them, including rejected changes |
| `service-b-down.log` | Service B stopped: Service A returns 503 and stores nothing |
| `security-tests.log` | 200, 204, 401 and 403 cases, including invalid tokens |
| `soap-tests.log`, `soap-fault.log` | SOAP response and SOAP Fault |
| `websocket-events.log` | subscription and pushed events |
| `tests.log` | full `dotnet test` output |
| `docker-communication.log` | containers talking to each other |
| `k8s-pods.log`, `k8s-communication.log` | pods running and services communicating in the cluster |
| `k8s-pod-replacement.log`, `k8s-rolling-update.log` | pod replacement and rolling update |
| `pipeline.log` | pipeline run |

## Versions

| Tool | Version |
|---|---|
| .NET SDK | 10.0.405 |
| Git | git version 2.56.1.windows.2 |
| Docker | Docker version 29.10.1, build c48360f |
| kind | kind version 0.33.0 |
| kubectl | Client Version: v1.36.1 |

| Package | Version |
|---|---|
| Grpc.AspNetCore, Grpc.Net.Client | 2.85.0 |
| Grpc.Tools | 2.86.0 |
| Google.Protobuf | 3.37.0 |
| CoreWCF.Http, CoreWCF.Primitives | 1.9.2 |
| Microsoft.AspNetCore.Authentication.JwtBearer | 10.0.16 |
| Swashbuckle.AspNetCore | 11.0.1 |
| System.IdentityModel.Tokens.Jwt | 8.25.0 |
| xunit, Microsoft.AspNetCore.Mvc.Testing | 2.9.3, 10.0.16 |

The build prints NuGet vulnerability warnings (NU1902, NU1903) for libraries pulled in indirectly by the token tool and the test projects. They do not affect the running services.

## Sources

Implemented with reference to the official documentation for gRPC on ASP.NET Core, CoreWCF, ASP.NET Core JWT bearer authentication, Swashbuckle (OpenAPI), WebSockets in ASP.NET Core, xUnit, Docker, kind and Kubernetes. No other external code is included.
