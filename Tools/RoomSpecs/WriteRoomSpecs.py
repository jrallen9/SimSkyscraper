"""Writes Docs/03_Workflows/Specs/RoomSpecs_BuiltBeforeS504.md: a short specification of each room that was built
before step S5-04, read from Rooms.csv, EntityCatalog.md and the text table, so it cannot drift from the data.
The lists below (which Formulas.md sections a room's rules are in, which rooms have full specifications of their own)
are kept by hand. Run from the repository root after the importer:
    python3 Tools/RoomSpecs/WriteRoomSpecs.py .
The game itself does not use this file.
"""
import csv, json, re, sys, os, glob
root=sys.argv[1]
rows=list(csv.DictReader(open(f'{root}/Assets/Data/Csv/Rooms.csv')))
text=json.load(open(f'{root}/Assets/Resources/Text/en.json'))
cat=open(f'{root}/Docs/02_Simulation/EntityCatalog.md').read()
def table(title):
    sec=cat.split('## '+title)[1].split('\n## ')[0]
    lines=[l for l in sec.split('\n') if l.startswith('| ') and not l.startswith('| Id') and not l.startswith('|---')]
    return {l.split('|')[1].strip(): [c.strip() for c in l.split('|')[2:-1]] for l in lines}
mind=table('What rooms give off and mind'); tech=table('Research tree')
opened={}
for tid,c in tech.items():
    for r in c[5].split(','):
        opened[r.strip()]=(c[0],c[1],c[2],c[3])
tb=open(f'{root}/Assets/Scripts/Tests/EditMode/TestBlueprints.cs').read()
const={v:k for a in re.findall(r'public const string ([^;]+);',tb) for k,v in re.findall(r'(\w+) = "(room\.[a-z_]+)"',a)}
tests={}
for f in glob.glob(f'{root}/Assets/Scripts/Tests/EditMode/*Tests.cs'):
    s=open(f).read()
    for rid,c in const.items():
        n=len(re.findall(r'TestBlueprints\.'+c+r'\b',s))
        if n: tests.setdefault(rid,[]).append((n,os.path.basename(f)[:-3]))
NEW={'room.restaurant','room.club','room.gym','room.theatre','room.market_hall','room.shop_outfitter','room.shop_books','room.data_relay','room.office_systems_ops'}
F={'lobby':'1, 15, 16','parking_garage':'49','transit_station':'57','docking_port':'62','elevated_rail_station':'64','air_taxi_deck':'64, 84','skybridge':'65, 80','sky_lobby':'20','garden':'23','loading_dock':'34','storage':'36','sanitation':'42','hydroponics':'37, 47','fabricator':'84','power_plant':'39, 40','water_plant':'39, 40','security_post':'6, 21, 83','kitchen':'51','clinic':'6, 21, 43, 83','owners_residence':'70','gallery':'70','vault':'71','data_hall':'78','school':'63','university':'63','maintenance_bay':'21, 24, 46','office_small':'7, 9, 29','shop_provisions':'32, 34, 87','shop_pharmacy':'43, 87','lounge':'23, 32, 85, 87','office_construction':'30, 50','office_civil_engineering':'30, 50','office_software':'30, 50, 89','office_repair':'46','bank_branch':'72, 73, 89','brokerage':'72, 74, 89','investment_house':'72, 76, 89','office_marketing':'30, 38, 89','lab':'30, 53, 89','office_medical_devices':'43, 44','office_automotive':'44, 84','apartment_small':'7, 9, 58','crew_quarters':'58, 59','technician_studio':'58, 59','professional_suite':'58, 59','research_residence':'58, 59','food_counter':'1, 16, 32, 34, 87'}
GROUP={'Entrance':'Infrastructure','Residential':'Homes','Workplace':'Offices'}
def kind(k): return 'general goods' if k=='General' else k.lower()
def money(v): return f'{int(float(v)):,}'
def nz(r,k): 
    try: return float(r[k])!=0
    except: return r[k] not in ('','None','General','false','ToFood','Sales','Security')
out=['# Room specifications: the rooms built before step S5-04','',
'Short specifications of the rooms that were built from a sprint line and never had one (Sprint5.md S5-04: "Existing rooms get a short specification written from what is built"). Each is written from the room as it stands on 28 December 2026: the numbers are read from `Assets/Data/Csv/Rooms.csv` and `EntityCatalog.md` and the words from the text table by `Tools/RoomSpecs/WriteRoomSpecs.py` (run it again after the importer; do not edit this page by hand), and the rules are in the sections of [Formulas.md](../../02_Simulation/Formulas.md) each names. Where a number here and the table differ, the table is right.','',
'The nine rooms added in step S5-04 have full specifications of their own: [evening venues](FeatureSpec_EveningVenues.md), [more shops](FeatureSpec_MoreShops.md) and [data links](FeatureSpec_DataLinks.md). The elevators are in [FeatureSpec_ElevatorScheduling.md](FeatureSpec_ElevatorScheduling.md), the sectors in [FeatureSpec_OutsideEconomyAndOfficeServices.md](FeatureSpec_OutsideEconomyAndOfficeServices.md), and the finance rooms and the owner\'s rooms in [FeatureSpec_FinanceInvestmentsAndOwnersWealth.md](FeatureSpec_FinanceInvestmentsAndOwnersWealth.md).','',
'**What holds for every room here.** Money is per day. Every room pays upkeep; a room marked "fixed" pays it whether used or not. Rooms open the moment they are paid for (OD-23). A tenant room earns the tower rent, and the levy on what its business takes in; its tenant warns and then leaves by the grace rules of Formulas.md 7. None has saved state of its own beyond what its Formulas section names. Each has a drawn toolbar icon; its picture in the tower is the code-drawn cel art until the art step S5-05. Almost every number is a first value that has been measured but not tuned by the owner; the balance pass is S5-10.','']
order=['Entrance','Structure','Residential','Workplace','Commercial']
titles={'Entrance':'Ways in','Structure':'Rooms the tower runs','Residential':'Homes','Workplace':'Offices and makers','Commercial':'Shops'}
count=0
for c in order:
    out+=['## '+titles[c],'']
    for r in rows:
        if r['Category']!=c or r['Id'] in NEW: continue
        count+=1
        rid=r['Id']; key=rid.split('.',1)[1]
        out.append(f"### {text[rid+'.name']} (`{rid}`)"); out.append('')
        out.append('- **What the player reads:** '+text.get(rid+'.summary','(no description)'))
        if rid in opened:
            t=opened[rid]; cond='' if t[3]=='nothing' else f', once the tower has {t[3]}'
            need='' if t[2]=='nothing' else ', after ' + ' and '.join('"'+tech[n.strip()][0]+'"' if n.strip() in tech else n.strip() for n in t[2].split(','))
            out.append(f'- **Earned by:** the research node "{t[0]}" ({t[1]} points{need}{cond}).')
        else: out.append('- **Earned by:** nothing. A new tower can build it from the first day.')
        place=[]
        pr=r['PlacementRules']
        if 'GroundOnly' in pr: place.append('ground floor only')
        if 'BelowGroundOnly' in pr: place.append('below ground only')
        if 'MinFloor' in pr: place.append(f"from floor {r['MinFloor']} up")
        if 'MaxFloor' in pr: place.append(f"no higher than floor {r['MaxFloor']}")
        if 'OutsideEdge' in pr: place.append('at an outside end of its floor')
        if nz(r,'MaxCount'): place.append(f"at most {r['MaxCount']} to a tower")
        w=f"{r['Width']} cells wide" + (f" (it can be drawn from {r['MinWidth']} to {r['MaxWidth']})" if nz(r,'MaxWidth') else '')
        out.append(f"- **Size and place:** {w}" + (', '+', '.join(place) if place else '') + '.')
        m=f"{money(r['BuildCost'])} to build, upkeep {money(r['BaseUpkeep'])}" + (' fixed' if r['UpkeepIsFixed']=='true' else '')
        if nz(r,'BaseRent'): m+=f", rent {money(r['BaseRent'])} at the first tier"
        if nz(r,'PowerDemand') or nz(r,'WaterDemand'): m+=f"; uses {r['PowerDemand']} power and {r['WaterDemand']} water"
        if nz(r,'PowerSupply'): m+=f"; supplies {r['PowerSupply']} power over {r['UtilityReachFloors']} floors each way"
        if nz(r,'WaterSupply'): m+=f"; supplies {r['WaterSupply']} water over {r['UtilityReachFloors']} floors each way"
        out.append('- **Money and utilities:** '+m+'.')
        who=[]
        if c=='Residential': who.append(f"{r['OccupantCapacity']} residents" + (f", built for {r['HousesType'].lower()} workers ({float(r['HousesShare']):.0%} of its places)" if nz(r,'HousesShare') else ', any type of worker'))
        if nz(r,'JobSlots'): who.append(f"{r['JobSlots']} jobs" + (f" for {r['WorkerType'].lower()} workers" if r['WorkerType']!='General' else ''))
        if nz(r,'RevenuePerStaff'): who.append(f"each staffed job earns its business {money(r['RevenuePerStaff'])} and costs it {money(r['WagePerStaff'])} in wages and {money(r['SuppliesPerStaff'])} in supplies")
        if r['Sector'] not in ('None',''): who.append(f"sector {r['Sector']}" + (f", buys from {r['InputSector']}" if r['InputSector'] not in ('None','') else ''))
        if nz(r,'VisitorCapacity'):
            v=f"room for {r['VisitorCapacity']} visitors"
            if nz(r,'SpendPerVisit'): v+=f" who spend {money(r['SpendPerVisit'])} a visit, {r['ExpectedVisitsPerDay']} visits a day expected"
            if r['OpenHour']!=r['CloseHour']: v+=f", open {r['OpenHour']} to {r['CloseHour']}"
            else: v+=', never closed'
            who.append(v)
        if nz(r,'ThroughputPerTick'): who.append(f"lets {r['ThroughputPerTick']} people a tick through" + (f", who arrive every {r['ArrivalEveryTicks']} ticks" if nz(r,'ArrivalEveryTicks') else '') + (f"; reaches {money(r['OutsideWorkerPool'])} outside workers and {money(r['OutsideJobPool'])} outside jobs" if nz(r,'OutsideWorkerPool') else '') + (f"; fare {r['FarePerUse']}" if nz(r,'FarePerUse') else '') + (f"; fee {r['FeePerUse']} when the parking fee is on" if nz(r,'FeePerUse') else ''))
        if who: out.append('- **Who uses it:** '+'; '.join(who)+'.')
        g=[]
        if nz(r,'StockCapacity'): g.append(f"a shelf of {r['StockCapacity']} units of {kind(r['StockKind'])}")
        if nz(r,'GoodsPerVisit'): g.append(f"{r['GoodsPerVisit']} a visit")
        if nz(r,'GoodsPerHour'): g.append(f"uses {r['GoodsPerHour']} an hour")
        if nz(r,'ProducePerHour'): g.append(f"makes {r['ProducePerHour']} an hour")
        if nz(r,'InputCapacity'): g.append(f"needs {r['InputPerUnit']} of {kind(r['InputKind'])} for each unit")
        if nz(r,'Input2Capacity'): g.append(f"and {r['Input2PerUnit']} of {kind(r['Input2Kind'])}")
        if nz(r,'SpoilPerDay'): g.append(f"{float(r['SpoilPerDay']):.0%} spoils a day")
        if nz(r,'FreightPerHour'): g.append(f"sends {r['FreightPerHour']} carts an hour")
        if nz(r,'WasteCartsPerHour'): g.append(f"fetches {r['WasteCartsPerHour']} carts of waste an hour")
        if g: out.append('- **Goods:** '+', '.join(g)+'.')
        s=[]
        if r['ProvidesService']=='true': s.append(f"{r['Service'].lower()} cover within {r['ReachTicks']} ticks of route, {r['ServiceCapacity']} calls a day")
        if nz(r,'AmenityValue'): s.append(f"an amenity worth {r['AmenityValue']} within {r['AmenityRadius']} ticks")
        if r['Teaches'] not in ('None',''): s.append(f"teaches {r['Teaches'].lower()} skills to {r['StudentCapacity']} working residents within {r['ReachTicks']} ticks, and their homes pay {float(r['TeachRentPremium']):.0%} more rent")
        if nz(r,'MealsPerDay'): s.append(f"cooks {r['MealsPerDay']} staff meals a day")
        if nz(r,'ResearchPerStaff'): s.append(f"{r['ResearchPerStaff']} research point a staffed job a day")
        if nz(r,'RepairWorkPerStaff'): s.append(f"{r['RepairWorkPerStaff']} units of repair work a staffed job a day")
        if nz(r,'CreditLine'): s.append(f"a credit line of {money(r['CreditLine'])} and working capital for {r['BankClients']} businesses")
        if nz(r,'BrokerLots'): s.append(f"narrows the owner's spread by {r['BrokerSpread']}, {r['BrokerLots']} more lots a day, bonds up to {money(r['BondCap'])}")
        if nz(r,'ManagedSectors'): s.append(f"manages {r['ManagedSectors']} sector funds")
        if nz(r,'ArtSlots') or nz(r,'LuxurySlots'): s.append(f"shows {r['ArtSlots']} works of art and {r['LuxurySlots']} luxury pieces")
        if nz(r,'VaultUnits'): s.append(f"holds {r['VaultUnits']} units of precious resources")
        if nz(r,'RackSlots'): s.append(f"holds {r['RackSlots']} racks")
        if r['IsSkyLobby']=='true': s.append('opens the next block of floors')
        if s: out.append('- **What it gives:** '+'; '.join(s)+'.')
        mm=mind.get(rid)
        if mm:
            n='gives off '+mm[0] if mm[0]!='none' else 'gives off nothing'
            if mm[1]!='0, 0, 0, 0': n+=f"; minds noise, odour, vibration and crowd by {mm[1]}"
            if mm[3]!='0, 0, 0': n+=f"; needs security, medical and maintenance cover by {mm[3]}"
            out.append('- **Neighbours and needs:** '+n+'.')
        out.append(f"- **Rules:** Formulas.md {F[key]}.")
        ts=[t for _,t in sorted(tests.get(rid,[]),reverse=True)[:4]]
        out.append('- **Tests:** '+(', '.join(f'`{t}`' for t in ts) if ts else 'the stress and invariant suites only.'))
        out.append('')
out+=['## Open questions','','- The owner has ruled on few of these numbers; they stand as measured first values until the balance pass (S5-10).','- Rooms whose rules rest on a reading that was never ruled are listed in Sprint4.md item 6 and Sprint5.md ("Choices built on the coordinator\'s picks").','']
open(f'{root}/Docs/03_Workflows/Specs/RoomSpecs_BuiltBeforeS504.md','w').write('\n'.join(out))
print(count)
