param([string]$Base = 'http://127.0.0.1:5085', [switch]$Fault)
$ErrorActionPreference = 'Stop'
if ($env:PGDATABASE -ne 'equipment_borrowing_lab5') { throw 'Set PGDATABASE to the disposable lab database.' }
function Db([string]$Query) {
    $result = & psql -w -X -At -v ON_ERROR_STOP=1 -c $Query
    if ($LASTEXITCODE) { throw 'PostgreSQL read failed' }
    return ($result -join ' ')
}
function Snapshot {
    Db 'SELECT json_agg(s ORDER BY "Id") FROM "Students" s; SELECT json_agg(e ORDER BY "Id") FROM "Equipment" e; SELECT json_agg(b ORDER BY "Id") FROM "Borrowings" b;'
}
function Http([string]$Method, [string]$Route, [int]$Expected, $Body) {
    $argsMap = @{ Uri="$Base/api/v1/$Route"; Method=$Method; SkipHttpErrorCheck=$true; TimeoutSec=10 }
    if ($null -ne $Body) {
        $argsMap.Body=ConvertTo-Json -InputObject $Body -Compress
        $argsMap.ContentType='application/json'
    }
    $response=Invoke-WebRequest @argsMap
    Write-Host "$Method $Route $($argsMap.Body) -> $($response.StatusCode) $($response.Content)"
    if ($response.Headers.Location) { Write-Host "Location $($response.Headers.Location)" }
    if ($response.StatusCode -ne $Expected) { throw "Expected HTTP $Expected" }
    if ($response.Content) { ConvertFrom-Json -AsHashtable -NoEnumerate $response.Content }
}
function Change([string]$Method, [string]$Route, [int]$Expected, $Body) {
    $before=Snapshot
    Write-Host "PostgreSQL before $before"
    $result=Http $Method $Route $Expected $Body
    $after=Snapshot
    Write-Host "PostgreSQL after $after"
    if ($Expected -ge 400 -and $before -cne $after) { throw 'Rejected request changed PostgreSQL state' }
    return ,$result
}
function Reset {
    & psql -w -X -q -v ON_ERROR_STOP=1 -f (Join-Path $PSScriptRoot 'lab5-reset.sql')
    if ($LASTEXITCODE) { throw 'Reset failed' }
    $script:students=@{}
    $script:equipment=@{}
    foreach ($row in (Http GET students 200)) { $students[$row.studentNumber]=$row.id }
    foreach ($row in (Http GET equipment 200)) { $equipment[$row.equipmentCode]=$row.id }
    $script:s1=$students['ST-100']; $script:s2=$students['ST-200']
    $script:s3=$students['ST-300']; $script:s4=$students['ST-400']
    $script:e1=$equipment['EQ-001']; $script:e2=$equipment['EQ-002']; $script:e6=$equipment['EQ-006']
}
$due=Db 'SELECT CURRENT_DATE + 2'
Write-Host "Calendar $(Db 'SELECT CURRENT_DATE'), due $due"
if ($Fault) {
    Reset
    $null=Change POST checkout-requests 500 @{studentId=$s4;equipmentIds=@($e2,$e6);expectedReturnDate=$due}
    return
}
Write-Host 'T01 and T06 read and query checks'
Reset
$before=Snapshot
foreach ($route in @('equipment?available=true',"students/$s1","equipment/$e1","students/$s1/borrowings",
    "students/$s4/borrowings","equipment/$e1/borrowings","equipment/$($equipment['EQ-003'])/borrowings",
    'borrowings','borrowings?search=%20aDa%20','borrowings?search=st-10','borrowings?search=caM',
    'borrowings?status=Active','borrowings?status=Returned','borrowings?search=no-matches',
    'borrowings?search=st-&status=Active&sort=expectedReturnDate&direction=desc')) { $null=Http GET $route 200 }
$history=Http GET "students/$s1/borrowings" 200
$active=($history | Where-Object status -eq Active).id
$null=Http GET "borrowings/$active" 200
foreach ($route in @('students/99999','equipment/99999','borrowings/99999','students/99999/borrowings','equipment/99999/borrowings','wrong-route')) { $null=Http GET $route 404 }
$null=Http DELETE equipment 405
$null=Http GET 'borrowings?status=invalid' 400
foreach ($sort in @('borrowedDate','expectedReturnDate')) {
    foreach ($direction in @('asc','desc')) {
        $rows=Http GET "borrowings?sort=$sort&direction=$direction" 200
        $ordered=$rows | Sort-Object -Property @{Expression={$_[$sort]};Descending=($direction -eq 'desc')}, @{Expression={$_.id}}
        if (($rows.id -join ',') -ne ($ordered.id -join ',')) { throw 'Unexpected sorting' }
    }
}
if ($before -cne (Snapshot)) { throw 'Reads changed state' }
Write-Host 'T02 students'
Reset
$student=Change POST students 201 @{studentNumber='ST-500';fullName='Eli Tan';contact=$null}
$null=Http GET "students/$($student.id)" 200
$null=Change PUT "students/$($student.id)" 200 @{studentNumber='ST-500';fullName='Eli Tan II';contact='lab@example.test'}
$null=Change POST students 400 @{studentNumber='ST-501';fullName=' '}
$null=Change POST students 409 @{studentNumber=' st-100 ';fullName='Duplicate'}
$null=Change PATCH "students/$s1/eligibility" 200 @{isEligible=$false}
$null=Change POST borrowings 409 @{studentId=$s1;equipmentId=$e2;expectedReturnDate=$due}
$active=((Http GET "students/$s1/borrowings" 200) | Where-Object status -eq Active).id
$null=Change POST "borrowings/$active/return" 200 @{}
$null=Change PATCH "students/$s1/eligibility" 200 @{isEligible=$true}
$null=Change POST borrowings 201 @{studentId=$s1;equipmentId=$e2;expectedReturnDate=$due}
$before=Snapshot
$null=Change PATCH "students/$s1/eligibility" 200 @{isEligible=$true}
if ($before -cne (Snapshot)) { throw 'Repeating eligibility changed state' }
Write-Host 'T03 equipment'
Reset
$item=Change POST equipment 201 @{equipmentCode='EQ-008';name='Light'}
$null=Http GET "equipment/$($item.id)" 200
$null=Change PUT "equipment/$($item.id)" 200 @{equipmentCode='EQ-008';name='Studio Light';description='LED'}
$edited=Change PUT "equipment/$e1" 200 @{equipmentCode='EQ-001';name='Camera';description='Case included'}
if ($edited.isAvailable) { throw 'Editing changed availability' }
$null=Change POST equipment 400 @{equipmentCode='EQ-009';name=' '}
$null=Change POST equipment 409 @{equipmentCode=' eq-001 ';name='Duplicate'}
$null=Change PUT "equipment/$e1" 400 @{equipmentCode='EQ-001';name='Camera';isAvailable=$true}
Write-Host 'T04 single checkout and return'
Reset
$loan=Change POST borrowings 201 @{studentId=$s4;equipmentId=$e2;expectedReturnDate=$due}
$null=Http GET "borrowings/$($loan.id)" 200
$null=Change POST borrowings 409 @{studentId=$s2;equipmentId=$e6;expectedReturnDate=$due}
$null=Change POST borrowings 409 @{studentId=$s4;equipmentId=$e1;expectedReturnDate=$due}
$null=Change POST borrowings 404 @{studentId=$s4;equipmentId=99999;expectedReturnDate=$due}
$null=Change POST borrowings 400 @{studentId=$s4;equipmentId=$e6;expectedReturnDate='bad-date'}
$null=Change POST "borrowings/$($loan.id)/return" 200 @{}
$returned=Http GET "borrowings/$($loan.id)" 200
if ($returned.status -ne 'Returned' -or !$returned.returnedDate) { throw 'Return did not persist' }
$null=Change POST "borrowings/$($loan.id)/return" 409 @{}
Write-Host 'T05 batch checkout'
Reset
$batch=Change POST checkout-requests 201 @{studentId=$s4;equipmentIds=@($e2,$e6);expectedReturnDate=$due}
if ($batch.borrowings.Count -ne 2) { throw 'Expected two borrowings' }
Reset
$null=Change POST borrowings 201 @{studentId=$s3;equipmentId=$e2;expectedReturnDate=$due}
Reset
$null=Change POST checkout-requests 201 @{studentId=$s1;equipmentIds=@($e2,$e6);expectedReturnDate=$due}
Reset
$null=Change POST checkout-requests 409 @{studentId=$s3;equipmentIds=@($e2,$e6);expectedReturnDate=$due}
$null=Change POST checkout-requests 400 @{studentId=$s4;equipmentIds=@($e2,$e2);expectedReturnDate=$due}
$null=Change POST checkout-requests 400 @{studentId=$s4;equipmentIds=@($e2);expectedReturnDate=$due}
$null=Change POST checkout-requests 409 @{studentId=$s4;equipmentIds=@($e1,$e2);expectedReturnDate=$due}
$null=Change POST checkout-requests 409 @{studentId=$s2;equipmentIds=@($e2,$e6);expectedReturnDate=$due}
$null=Change POST checkout-requests 404 @{studentId=$s4;equipmentIds=@($e2,99999);expectedReturnDate=$due}
$null=Change POST checkout-requests 400 @{studentId=$s4;equipmentIds=@($e2,$e6);expectedReturnDate='bad-date'}
