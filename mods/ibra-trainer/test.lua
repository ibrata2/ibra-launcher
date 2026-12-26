local frame,timer,unload;local keys={};local visible=false;local seen={};local events={};local p=101;local online=false;local body=0;local calls={};local health=50;local data={};local all={}
local function f(n,...) calls[#calls+1]={n,...}
 if n=='PLAYER::IS_PLAYER_ONLINE' then return online end
 if n=='PLAYER::PLAYER_PED_ID' then return p end
 if n=='ENTITY::DOES_ENTITY_EXIST' then return true end
 if n=='ENTITY::IS_ENTITY_DEAD' then return false end
 if n=='PED::IS_PED_IN_ANY_VEHICLE' then return false end
 if n=='ENTITY::GET_ENTITY_MAX_HEALTH' then return 100 end
 if n=='ENTITY::SET_ENTITY_HEALTH' then health=select(2,...) end
 if n=='ENTITY::GET_ENTITY_COORDS' then return {x=1,y=2,z=3} end
end
vh={
 api=2,native_id=function()return 1 end,native=f,flow_state=function()return {busy=false,ticking=true}end,
 store={get=function(k,d)return data[k] or d end,set=function(k,v)data[k]=v end},
 draw={rect=function()end,image=function()end,text=function(t)seen[t]=true end},
 texture=function()return 1 end,font=function()return 0 end,joaat=function(s)return #s end,
 input_claim=function()return 1 end,input_owner=function()visible=true;return 1 end,input_owner_close=function()visible=false end,input_is_top=function()return true end,
 on_frame=function(x)frame=x end,every=function(_,x)timer=x end,on_unload=function(x)unload=x end,on=function(n,x)events[n]=x end,
 ticks=function()return 100 end,key_pressed=function(k)return keys[k] or false end,asking=function()return false end,
 notify=function(s)all[#all+1]=s end,log=function()end,after=function(_,x)x()end,
 ped_body=function()return {{id=999,value=body}}end,ped_body_set=function(p,id,v)assert(id==999);body=v;return true end,
 ped_worn_keys=function()return {{item=10,category=3,key='abcdefghijkl'}}end,ped_worn_equip=function()return true end,
 ask_text=function(_,_,cb)cb('body')end
}
dofile('scripts/ibra-trainer/main.lua')
local function press(k)keys={[k]=true};frame();keys={} end
local function show()frame()end
assert(frame and timer and unload)
press('F4');assert(visible);show();assert(seen['IBRA TRAINER'])
press('DOWN');press('0x0D');show();assert(seen['اللاعب'])
press('0x0D');timer();assert(calls[#calls][1]=='ENTITY::SET_ENTITY_INVINCIBLE' and calls[#calls][3]==true)
for i=1,3 do press('DOWN')end
press('0x0D');assert(health==100)
press('DOWN');press('DOWN');press('0x0D');show();assert(seen['محرر الجسم التفصيلي'])
press('0x0D');show();assert(seen['خاصية 000003E7'])
press('DOWN');press('RIGHT');assert(body==.1)
press('LEFT');assert(body==0)
press('F4');assert(not visible)
unload();assert(not visible)
online=true;press('F4');assert(not visible)
print('IBRA trainer mock: F4, menu order, health, immunity, dynamic body slider, back/close, online guard passed')
