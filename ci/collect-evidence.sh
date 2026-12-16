export JWT_SIGNING_KEY=$(tr -d '\r\n' < ~/jwt-key.txt)
dotnet build tools/TokenGen -v q > /dev/null
A="Authorization: Bearer $(dotnet run --no-build --project tools/TokenGen -- admin | tail -n 1 | tr -d '\r\n')"
J="Content-Type: application/json"
API=http://localhost:8080/api
call() { echo; echo "### $1"; shift; curl -s -i "$@"; echo; }
body() { echo "{\"teamId\":\"$1\",\"courseId\":\"4334-R1\",\"seats\":$2}"; }

call "reset" -X POST $API/admin/reset -H "$A"
ID=$(curl -s -X POST $API/enrolments -H "$A" -H "$J" -d "$(body team1 3)" | grep -o '"id":"[^"]*"' | cut -d'"' -f4)
echo "created $ID"
call "read" $API/enrolments/$ID -H "$A"
call "duplicate team (409)" -X POST $API/enrolments -H "$A" -H "$J" -d "$(body team1 2)"
call "6 seats (400)" -X POST $API/enrolments -H "$A" -H "$J" -d "$(body team2 6)"
call "update (200)" -X PUT $API/enrolments/$ID -H "$A" -H "$J" -d '{"seats":5}'
call "cancel (204)" -X DELETE $API/enrolments/$ID -H "$A"
call "cancel again (409)" -X DELETE $API/enrolments/$ID -H "$A"

echo; echo "### gRPC duplicate release (FailedPrecondition)"
MSYS_NO_PATHCONV=1 docker run --rm -v "$(pwd -W)/protos:/protos" fullstorydev/grpcurl \
  -plaintext -import-path /protos -proto capacity.proto \
  -d "{\"reservation_id\":\"$ID\"}" host.docker.internal:8081 capacity.CapacityService/Release 2>&1

curl -s -o /dev/null -X POST $API/admin/reset -H "$A"
for i in $(seq 1 870); do
  curl -s -o /dev/null -X POST $API/enrolments -H "$A" -H "$J" -d "$(body load$i 5)"
done
call "insufficient capacity after 870 x 5 seats (409)" -X POST $API/enrolments -H "$A" -H "$J" -d "$(body last 5)"
call "reset" -X POST $API/admin/reset -H "$A"
