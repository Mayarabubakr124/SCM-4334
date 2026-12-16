# SCM-4334: Training Enrolment Microservices

Assignment number: 4334. Project: Training.

## Services
- **Enrolment (Service A, port 8080):** REST `/api/enrolments`, SOAP `/soap/availability`, WebSocket `/ws`, Swagger `/swagger`
- **Seat capacity (Service B, port 8081):** gRPC, defined in `protos/capacity.proto`

## Configuration (`assignment-config.json`)
- Capacities: 4334-R1 = 4354, 4334-R2 = 4359, 4334-R3 = 4364
- At most 5 seats per enrolment
- One active enrolment per team per course

## Security
REST and WebSocket need a JWT. PUT, DELETE and reset need the `admin` role.
The signing key comes from `JWT_SIGNING_KEY` (at least 32 characters) and is not stored in the repo.

## Run locally (Git Bash)
```bash
# use the same key in every terminal
[ -f ~/jwt-key.txt ] || openssl rand -hex 32 > ~/jwt-key.txt
export JWT_SIGNING_KEY=$(tr -d "\r\n" < ~/jwt-key.txt)
dotnet run --project src/Capacity.Service &
dotnet run --project src/Enrolment.Service --urls http://localhost:8080
```
Token (same key in that terminal): `dotnet run --project tools/TokenGen -- admin` (or `user`)

WebSocket client: set `WS_TOKEN` to a token, then `dotnet run --project tools/WsClient -- 4334-R1`

## Tests
```bash
dotnet test
bash ci/pipeline.sh
```

## Docker
```bash
docker build -f src/Capacity.Service/Dockerfile -t scm-4334-capacity:1.0.0 .
docker build -f src/Enrolment.Service/Dockerfile -t scm-4334-enrolment:1.0.0 .
```

## Kubernetes (kind)
```bash
kind create cluster --name scm-4334
kind load docker-image scm-4334-capacity:1.0.0 scm-4334-enrolment:1.0.0 --name scm-4334
kubectl create namespace scm-4334
kubectl -n scm-4334 create secret generic jwt-secret --from-literal=JWT_SIGNING_KEY="$JWT_SIGNING_KEY"
kubectl apply -f k8s/
kubectl -n scm-4334 port-forward deployment/enrolment 8080:8080
```

## Documents and evidence
- `docs/openapi.json`, `docs/availability.wsdl`
- `docs/evidence/`: REST and gRPC, Service B failure, security, SOAP, WebSocket, tests, Docker, Kubernetes and pipeline logs

## Versions and packages
```
10.0.405
Docker version 29.10.1, build c48360f
kind version 0.33.0
  Determining projects to restore...
C:\Users\MAYAR\dev\SCM-4334\tools\TokenGen\TokenGen.csproj : warning NU1903: Package 'Microsoft.Bcl.Cryptography' 10.0.2 has a known high severity vulnerability, https://github.com/advisories/GHSA-jhxf-6qff-p2jg [C:\Users\MAYAR\dev\SCM-4334\SCM.slnx]
C:\Users\MAYAR\dev\SCM-4334\src\Enrolment.Service\Enrolment.Service.csproj : warning NU1903: Package 'Microsoft.Bcl.Cryptography' 10.0.2 has a known high severity vulnerability, https://github.com/advisories/GHSA-jhxf-6qff-p2jg [C:\Users\MAYAR\dev\SCM-4334\SCM.slnx]
C:\Users\MAYAR\dev\SCM-4334\tests\Enrolment.Tests\Enrolment.Tests.csproj : warning NU1902: Package 'Microsoft.AspNetCore.WebUtilities' 2.3.10 has a known moderate severity vulnerability, https://github.com/advisories/GHSA-6527-9fp8-r4x6 [C:\Users\MAYAR\dev\SCM-4334\SCM.slnx]
C:\Users\MAYAR\dev\SCM-4334\tests\Enrolment.Tests\Enrolment.Tests.csproj : warning NU1903: Package 'Microsoft.Bcl.Cryptography' 10.0.2 has a known high severity vulnerability, https://github.com/advisories/GHSA-jhxf-6qff-p2jg [C:\Users\MAYAR\dev\SCM-4334\SCM.slnx]
  All projects are up-to-date for restore.
Project 'Capacity.Service' has the following package references
   [net10.0]: 
   Top-level Package      Requested   Resolved
   > Grpc.AspNetCore      2.85.0      2.85.0  

Project 'Enrolment.Service' has the following package references
   [net10.0]: 
   Top-level Package                                    Requested   Resolved
   > CoreWCF.Http                                       1.*         1.9.2   
   > CoreWCF.Primitives                                 1.*         1.9.2   
   > Google.Protobuf                                    3.37.0      3.37.0  
   > Grpc.Net.Client                                    2.85.0      2.85.0  
   > Grpc.Tools                                         2.86.0      2.86.0  
   > Microsoft.AspNetCore.Authentication.JwtBearer      10.0.*      10.0.16 
   > Swashbuckle.AspNetCore                             11.0.1      11.0.1  

Project 'Capacity.Tests' has the following package references
   [net10.0]: 
   Top-level Package                Requested   Resolved
   > coverlet.collector             6.0.4       6.0.4   
   > Microsoft.NET.Test.Sdk         17.14.1     17.14.1 
   > xunit                          2.9.3       2.9.3   
   > xunit.runner.visualstudio      3.1.4       3.1.4   

Project 'Enrolment.Tests' has the following package references
   [net10.0]: 
   Top-level Package                       Requested   Resolved
   > coverlet.collector                    6.0.4       6.0.4   
   > Microsoft.AspNetCore.Mvc.Testing      10.0.*      10.0.16 
   > Microsoft.NET.Test.Sdk                17.14.1     17.14.1 
   > System.IdentityModel.Tokens.Jwt       8.25.0      8.25.0  
   > xunit                                 2.9.3       2.9.3   
   > xunit.runner.visualstudio             3.1.4       3.1.4   

Project 'TokenGen' has the following package references
   [net10.0]: 
   Top-level Package                      Requested   Resolved
   > System.IdentityModel.Tokens.Jwt      8.25.0      8.25.0  

Project 'WsClient' has the following package references
   [net10.0]: No packages were found for this framework.
```

## Run the containers
```bash
docker network create scm-4334-net
docker run -d --name capacity --network scm-4334-net scm-4334-capacity:1.0.0
docker run -d --name enrolment --network scm-4334-net -p 8080:8080 -e CAPACITY_URL=http://capacity:8081 -e JWT_SIGNING_KEY="$JWT_SIGNING_KEY" scm-4334-enrolment:1.0.0
```
