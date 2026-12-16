export JWT_SIGNING_KEY=$(tr -d '\r\n' < ~/jwt-key.txt)
dotnet build tools/TokenGen -v q > /dev/null
tok() { dotnet run --no-build --project tools/TokenGen -- $1 | tail -n 1 | tr -d '\r\n'; }
check() {
  name=$1; want=$2; shift 2
  got=$(curl -s -o /dev/null -w "%{http_code}" "$@")
  [ "$got" = "$want" ] && r=PASS || r=FAIL
  echo "$r  $name (expected $want, got $got)"
}
A="Authorization: Bearer $(tok admin)"
U="Authorization: Bearer $(tok user)"
J="Content-Type: application/json"
API=http://localhost:8080/api

check "admin reset" 204 -X POST $API/admin/reset -H "$A"
ID=$(curl -s -X POST $API/enrolments -H "$U" -H "$J" -d '{"teamId":"team1","courseId":"4334-R1","seats":3}' | grep -o '"id":"[^"]*"' | cut -d'"' -f4)
check "user read" 200 $API/enrolments/$ID -H "$U"
check "no token" 401 $API/enrolments/$ID
check "user PUT" 403 -X PUT $API/enrolments/$ID -H "$U" -H "$J" -d '{"seats":4}'
check "user DELETE" 403 -X DELETE $API/enrolments/$ID -H "$U"
check "admin PUT" 200 -X PUT $API/enrolments/$ID -H "$A" -H "$J" -d '{"seats":4}'
check "admin DELETE" 204 -X DELETE $API/enrolments/$ID -H "$A"
check "user reset" 403 -X POST $API/admin/reset -H "$U"
check "health" 200 http://localhost:8080/health
for m in expired wrongkey wrongaud wrongissuer; do
  check "$m token" 401 $API/enrolments/$ID -H "Authorization: Bearer $(tok $m)"
done
