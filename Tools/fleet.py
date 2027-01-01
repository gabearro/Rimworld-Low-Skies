"""Generate VF blueprints, roles, component hitboxes, launch curves and CE armor."""
from defs import ET, add, fields, listing, write, point, mod, root, json
from progression import frame, write_progression
geometry=json.loads((root/'Art/Geometry.json').read_text())
def curve(parent,name,xy):
    c=add(parent,name,Class='SmashTools.BezierCurve')
    listing(c,'points',[point(*pair) for pair in xy])
def protocols(parent):
    launcher=add(parent,'li',Class='Vehicles.CompProperties_VehicleLauncher')
    fields(launcher,fuelConsumptionWorldMultiplier=7,controlInFlight='true',canRoofPunch='false')
    proto=add(launcher,'launchProtocol',Class='Vehicles.PropellerTakeoff')
    for land in [False,True]:
        e=add(proto,'landingProperties' if land else 'launchProperties',Class='Vehicles.PropellerProtocolProperties')
        fields(e,maxTicks=230,maxTicksVertical=130,maxTicksPropeller=140,forcedRotation='East',lockShadowZ='true')
        curve(e,'angularVelocityPropeller',[(0,17),(.65,4),(1,0)] if land else [(0,0),(.35,6),(1,17)])
        curve(e,'xPositionCurve',[(0,-154),(.44,-54),(.72,-1),(1,0)] if land else [(0,0),(.31,2),(.62,62),(1,154)])
        curve(e,'zPositionCurve',[(0,12),(.6,6),(1,0)] if land else [(0,0),(.4,4),(1,12)])
        curve(e,'zPositionVerticalCurve',[(0,5),(.75,0.2),(1,0)] if land else [(0,0),(.4,.6),(1,5)])
        curve(e,'rotationCurve',[(0,3),(.64,-5),(1,0)] if land else [(0,0),(.23,5),(1,2)])
        curve(e,'shadowAlphaVerticalCurve',[(0,.2),(1,.65)] if land else [(0,.65),(1,.2)])
def roles(parent,f,half):
    e=add(parent,'roles')
    def role(key,label,slots,cells,handling='',exposed=False):
        if not slots:return
        r=add(e,'li')
        fields(r,key=key,label=label,slots=slots,slotsToOperate=1 if handling=='Movement' else 0)
        if handling:listing(r,'handlingTypes',[handling])
        if handling=='Turret':listing(r,'turretIds',['LS_'+key])
        if exposed:fields(r,exposed='false',chanceToHit=0.14,comfort=0.25)
        if key=='rescue':fields(r,comfort=0.95)
        listing(add(r,'hitbox'),'cells',[point(*pair) for pair in cells])
    role('pilot','pilot',1,[(0,half),(0,half-1)],'Movement')
    role('gunner','mount gunner',1,[(1,half-1),(-1,half-1)],'Turret')
    role('doors','door shooter',f['doors'],[(-1,1),(1,1),(-1,0),(1,0)],'Turret',True)
    role('passenger','cabin passenger',f['cabin'],[(0,0),(0,1),(1,0),(-1,0)])
    role('rescue','rescue litter',f['litter'],[(-1,-1),(0,-1),(1,-1)])
def components(parent,f,h):
    e=add(parent,'components')
    def part(key,label,mult,cells,internal=False,flight=False,tank=False):
        comp=add(e,'li');fields(comp,key=key,label=label,depth='Internal' if internal else 'External',health=round(f['health']*mult))
        listing(add(comp,'hitbox'),'cells',[point(*pos) for pos in cells])
        if flight:
            listing(comp,'categories',['FlightSpeed','FlightControl'])
            add(comp,'priorityStatEfficiency','true')
        if tank:add(add(comp,'reactors'),'li',Class='Vehicles.Reactor_FuelLeak')
    part('Cockpit','cockpit glass',.56,[(x,h) for x in (-1,0,1)])
    part('Power','turboshaft',.72,[(0,0),(0,1),(0,-1)],True,True)
    part('Mast','rotor head',.66,[(0,0),(0,1)],False,True)
    part('Tank','fuel cell',.48,[(-1,0),(1,0),(0,-1)],True,tank=True)
    part('Controls','flight controls',.45,[(0,h),(0,h-1)],True,True)
    part('Tail','tail boom',.62,[(x,z) for z in range(-h,0) for x in (-1,0,1)])
    part('Cabin','load frame' if f['name']=='Trestle' else 'cabin frame',1,[(x,z) for x in (-1,0,1) for z in range(0,h)])
    part('Port','port float' if f['water'] else 'port landing gear',.39,[(-1,z) for z in range(-1,h)])
    part('Starboard','starboard float' if f['water'] else 'starboard landing gear',.39,[(1,z) for z in range(-1,h)])
def overlay(parent,f):
    elements=add(add(parent,'drawProperties'),'graphicOverlays')
    for idx in range(2 if f['name']=='Kestrel' else 1):
        layer=add(elements,'li')
        fields(layer,identifier='LS_MainRotor'+str(idx),rotation=60*idx)
        g=add(layer,'graphicData')
        def anchor(view):
            x,z=geometry[f['name']]['views'][view]['rotor2' if idx else 'rotor']
            return point(x,0,z)
        d=f['rotor']
        fields(g,texPath='LowSkies/Rotors/'+f['name']+'Rotor',graphicClass='Vehicles.Graphic_ReversePropeller' if idx else 'Vehicles.Graphic_Propeller',
            drawSize=point(d,d),shaderType='Cutout',layer=7+idx,
            drawOffsetNorth=anchor('north'),drawOffsetSouth=anchor('south'),
            drawOffsetEast=anchor('east'),drawOffsetWest=anchor('west'))
def generate(f,patch):
    tree=ET.Element('Defs')
    n=f['name'];key='LS_'+n
    count=f['cabin']+2+f['doors']+f['litter']
    crew=['1 pilot','1 mount gunner']
    for kind,slots in [('door shooter',f['doors']),('cabin passenger',f['cabin']),('rescue litter',f['litter'])]:
        if slots:crew.append(str(slots)+' '+kind+('s' if slots>1 else ''))
    desc=f['flavor']+'\\n\\n'+str(count)+' seats including '+', '.join(crew[:-1])+' and '+crew[-1]+'.'
    mount='One weapon mount.' if f['mounts']==1 else 'Two independent weapon mounts.'
    desc+='\\n'+mount+' Uses chemfuel.'
    desc+='\\n\\nUse Customize while parked to install aircraft weapons. Use Load cargo and Fit weapons for any reusable ranged weapon. The weapon counts toward total payload. Use the reload menu to choose ammunition. In Cargo, open Ammo targets to set how much spare ammunition to keep on board. Loaded magazines count toward weight separately.'
    v=add(tree,'Vehicles.VehicleDef',ParentName='BaseVehiclePawn')
    fields(v,defName=key,label=f['code']+' '+n,description=desc,thingClass='LowSkies.Helicopter',buildDef=key+'_Build',
        nameable='true',seeThroughFog='true',hasCustomRectForSelector='true',size=point(*f['foot']),techLevel='Industrial',type='Air',
        vehicleCategory='Combat' if n in ('Kestrel','Shrike') else 'Transport',fillPercent=.75)
    add(v,'canCaravan','false',LockSetting='True')
    def graphics(t,className):
        g=add(t,'graphicData')
        fields(g,texPath='LowSkies/Hulls/'+n+'/'+n,graphicClass=className,drawSize=point(*geometry[n]['draw']),drawRotated='true' if className=='Vehicles.Graphic_Vehicle' else 'false')
        return g
    g=graphics(v,'Vehicles.Graphic_Vehicle')
    fields(g,shaderType='CutoutComplexPattern',color='(75, 75, 75)',colorTwo='(145, 145, 145)',colorThree='(60, 60, 60)')
    fields(add(v,'statBases'),ArmorRating_Blunt=f['armor'][1],ArmorRating_Sharp=f['armor'][0],ArmorRating_Heat=.96,MarketValue=f['price'],Flammability=.48)
    for stat,val in zip(('ArmorRating_Sharp','ArmorRating_Blunt'),f['armor'][2:]):
        op=add(patch,'Operation',Class='PatchOperationReplace')
        add(op,'xpath','Defs/Vehicles.VehicleDef[defName="'+key+'"]/statBases/'+stat)
        add(add(op,'value'),stat,val)
    st=add(v,'vehicleStats')
    fields(st,Mass=f['mass'],CargoCapacity=f['cargo'],RepairRate=1,FlightSpeed=f['speed'])
    add(st,'MoveSpeed',0,LockSetting='True')
    fields(add(v,'race'),baseBodySize=round(f['foot'][1]*.45,2))
    sound='LS_Rotor'+('Heavy' if n=='Trestle' else 'Light' if n in ('Kestrel','Lantern') else 'Medium')
    events=add(v,'soundSustainersOnEvent')
    for start,stop in [('AerialVehicleLaunch','AerialVehicleLeftMap'),('AerialVehicleLanding','Spawned'),('AerialVehicleCrashLanding','Spawned')]:
        fields(add(events,'li'),start=start,stop=stop,value=sound)
    overlay(v,f)
    props=add(v,'properties')
    fields(props,diagonalRotation='false',visibilityWeight=2.5)
    if not f['water']:add(props,'customTerrainCosts',DisallowTerrainWithTag='Water')
    roles(props,f,f['foot'][1]//2);components(v,f,f['foot'][1]//2)
    comps=add(v,'comps')
    fields(add(comps,'li',Class='Vehicles.CompProperties_FueledTravel'),fuelType='Chemfuel',leakDef='Filth_Fuel',
        fuelConsumptionRate=f['cruise'],fuelCapacity=f['fuel'])
    protocols(comps)
    add(add(comps,'li',Class='Vehicles.CompProperties_UpgradeTree'),'def',key+'_Upgrades')
    extension=add(add(v,'modExtensions'),'li',Class='LowSkies.Airframe')
    fields(extension,rotorSound=sound,mounts=f['mounts'],rescueRadius=f['winch'],
        amphibious=str(f['water']).lower(),freightHook=str(n=='Trestle').lower(),maxGunMass=f['massLimit'],mapSpeed=f['transit'],maneuverSpeed=f['tactical'])
    views=geometry[n]['views']
    if n=='Trestle':
        unit=geometry[n]['craneUnit']
        pod=geometry[n]['freight']
        fields(extension,craneUnit=round(unit,8),
            eyeSpacing=point(round(pod['eyeY']*unit,6),round(pod['eyeX']*unit,6)),
            podSpan=point(*(round(d*unit,6) for d in pod['span'])))
    fields(extension,shadow=n,discRadius=f['rotor']/2,mastAhead=views['east']['rotor'][0],dryMass=f['mass'],
        swirl=0 if n=='Kestrel' else .18)
    if f['winch']:add(extension,'hoistOffset',{'Shrike':2.13,'Gannet':1.18,'Lantern':.52}[n])
    fields(extension,doorSpan={'Lantern':1.26,'Gannet':2.61,'Trestle':1.17,'Shrike':2.48,'Kestrel':1.17}[n])
    for name in ['mount','mount2','podRail','hook','podCenter','doorRight','doorLeft']:
        if name in views['north']:
            listing(extension,name,[point(*views[heading][name]) for heading in ['north','east','south','west']])
    b=add(tree,'Vehicles.VehicleBuildDef',ParentName='VehicleBaseBuildable')
    fields(b,defName=key+'_Build',label=f['code']+' '+n,description=desc,thingToSpawn=key,size=point(*f['foot']),
        techLevel='Industrial',soundImpactDefault='BulletImpact_Metal')
    graphics(b,'Graphic_Multi')
    frame(b,f)
    # The visible wreck follows the original draw size but reserves only its
    # center. VF already drops cargo and production materials on destruction.
    wreck=add(tree,'ThingDef',ParentName='BuildingBase')
    fields(wreck,defName=key+'_Wreck',label=n+' wreck',
        description='The twisted remains of a '+n+'. Survivors can walk through the debris. Deconstruct the wreck to recover scrap steel.',
        passability='PassThroughOnly',altitudeLayer='ItemImportant',pathCost=28,fillPercent=.12,rotatable='true',
        leaveResourcesWhenKilled='false')
    fields(add(wreck,'graphicData'),texPath='LowSkies/Wrecks/'+n,graphicClass='Graphic_Multi',
        drawSize=point(*geometry[n]['draw']),drawRotated='false')
    fields(add(wreck,'statBases'),MaxHitPoints=145,WorkToBuild=2300,Mass=140,Flammability=.12)
    fields(add(wreck,'costList'),Steel=round(f['mass']/52))
    fields(add(wreck,'building'),isInert='true')
    write(mod/'1.7/Defs/VehicleDefs'/(n+'.xml'),tree)
if __name__=='__main__':
    sounds=ET.Element('Defs')
    for title,pitch in [('Heavy','0.83~0.86'),('Medium','0.97~1.01'),('Light','1.10~1.14')]:
        sound=add(sounds,'SoundDef')
        fields(sound,defName='LS_Rotor'+title,sustain='true',context='MapOnly',maxSimultaneous=2,priorityMode='PrioritizeNearest')
        sub=add(add(sound,'subSounds'),'li')
        fields(sub,muteWhenPaused='true',pitchRange=pitch,volumeRange='23~23',sustainAttack=1.1,sustainRelease=1.15)
        fields(add(add(sub,'grains'),'li',Class='AudioGrain_Clip'),clipPath='LowSkies/Rotors')
    write(mod/'1.7/Defs/FlightSounds.xml',sounds)
    patch=ET.Element('Patch')
    fleet=json.loads((root/'Fleet.json').read_text())
    for f in fleet:generate(f,patch)
    write_progression(fleet)
    write(mod/'Compatibility/CE/Patches/Armor.xml',patch)
