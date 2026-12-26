-- IBRA TRAINER: original single-player overlay for the IBRA Nightlife suite.
-- Public ViceHook 0.31.0 Lua API only. No ViceX source, assets or data.
local V=vh
local lang=V.store.get('language','ar')=='en' and 'en' or 'ar'
local function L(ar,en) return lang=='ar' and ar or en end
local function notice(ar,en) V.notify(L(ar,en)) end
local function native(name,...)
 if not V.native_id(name) then return false,nil end
 local ok,r=pcall(V.native,name,...)
 if not ok then V.log('IBRA Trainer native: '..name..' '..tostring(r));return false,nil end
 return true,r
end
local function get(n,...) local ok,v=native(n,...);if ok then return v end end
local function player()
 local p=get('PLAYER::PLAYER_PED_ID')
 if p and get('ENTITY::DOES_ENTITY_EXIST',p)==true and get('ENTITY::IS_ENTITY_DEAD',p)==false then return p end
end
local function free()
 if get('PLAYER::IS_PLAYER_ONLINE')~=false then return nil end
 local flow=V.flow_state()
 if not flow or flow.busy~=false or flow.ticking~=true then return nil end
 return player()
end
local function check()
 local p=free(); if not p then notice('متاح بالتجوال الحر فقط','Free roam only') end;return p
end
local function car(p)
 if get('PED::IS_PED_IN_ANY_VEHICLE',p,false,false,false)~=true then return nil end
 local v=get('PED::GET_VEHICLE_PED_IS_USING',p,false)
 if v and get('ENTITY::DOES_ENTITY_EXIST',v)==true then return v end
end
local function status(ok)
 if ok then notice('تم تنفيذ الطلب','Action accepted') else notice('اللعبة لم تؤكد التنفيذ','Game did not confirm the action') end
end
local function call(n,...) local ok,r=native(n,...); return ok and r~=false end
local function async(fn) V.after(0,function() local ok,err=pcall(fn);if not ok then V.log('IBRA Trainer: '..tostring(err));status(false) end end) end
local function own(n,...)
 local p=check();if p then status(call(n,p,...)) end
end
local function vehicle(n,...)
 local p=check();local v=p and car(p)
 if not v then return notice('اصعد للسيارة أولاً','Enter a vehicle first') end
 status(call(n,v,...))
end
local open=false;local owner;local cursor=1;local stack={};local page='home';local scroll=1
local logo=V.texture('logo.png')
local flags={};local original={};local effectPed;local bodyRows={};local bodyOriginal={};local worn={};local outfits={};local places=V.store.get('places',{})
if type(places)~='table' then places={} end
local bodyPed;local selectedPlace=1; local hour=12;local speed=1; local lastPos;local hud={fps=false,coords=false,speed=false}
local function shut()
 if owner then V.input_owner_close(owner);owner=nil end
 open=false
end
local function toggleMenu()
 if open then return shut() end
 if get('PLAYER::IS_PLAYER_ONLINE')~=false then return end
 local o,why=V.input_owner('IBRA TRAINER','keyboard,pad,mouse')
 if not o then V.log('IBRA input: '..tostring(why));return end
 owner=o;open=true;page='home';stack={};cursor=1;scroll=1
end
local function go(id) stack[#stack+1]={page=page,cursor=cursor,scroll=scroll};page=id;cursor=1;scroll=1 end
local function back()
 local s=table.remove(stack)
 if not s then shut() else page=s.page;cursor=s.cursor;scroll=s.scroll end
end
local function btn(ar,en,fn) return {ar=ar,en=en,run=fn} end
local function link(ar,en,id) return btn(ar,en,function() go(id) end) end
local function setting(ar,en,read,change) return {ar=ar,en=en,read=read,change=change,run=function() change(1) end} end
local function switch(ar,en,tab,key)
 return setting(ar,en,function() return tab[key] and L('تشغيل','ON') or L('إيقاف','OFF') end,function() tab[key]=not tab[key] end)
end
local function refreshBody()
 local p=check();if not p then return end
 local rows,why=V.ped_body(p)
 if type(rows)~='table' then return notice('محرر الجسم غير متاح لهذه الشخصية','Body editor unavailable for this character') end
 bodyPed=p;bodyRows={};bodyOriginal={}
 for _,r in ipairs(rows) do if type(r.id)=='number' and type(r.value)=='number' and r.value==r.value then
  bodyRows[#bodyRows+1]={id=r.id,value=r.value};bodyOriginal[r.id]=r.value
 end end
 table.sort(bodyRows,function(a,b)return a.id<b.id end)
 if #bodyRows==0 then return notice('لا توجد خصائص جسم مقروءة','No readable body controls') end
 go('body')
end
local function bodyChange(r,d)
 local p=check();if not p then return end
 if p~=bodyPed then return notice('أعد فتح المحرر بعد تغيير الشخصية','Reopen editor after changing character') end
 local v=math.max(-10,math.min(10,math.floor((r.value+d*.1)*10+.5)/10))
 local ok,result=pcall(V.ped_body_set,p,r.id,v)
 if ok and result==true then r.value=v else status(false) end
end
local function resetBody(p)
 if p~=bodyPed then return status(false) end
 for _,r in ipairs(bodyRows) do local v=bodyOriginal[r.id];if v and V.ped_body_set(p,r.id,v)==true then r.value=v end end
end
local function getClothes()
 local p=check();if not p then return end
 local items=V.ped_worn_keys(p)
 if type(items)~='table' then return notice('تعذر قراءة الملابس','Could not read clothing') end
 worn=items;go('wardrobe')
end
local function saveLook()
 local p=check();if not p then return end
 local items=V.ped_worn_keys(p);if type(items)~='table' then return status(false) end
 local a={};for _,r in ipairs(items) do if type(r.key)=='string' and #r.key==12 then a[#a+1]=r.key:gsub('.',function(c)return string.format('%02x',c:byte()) end) end end
 if #a==0 then return status(false) end
 V.store.set('outfit',a);status(true)
end
local function applyLook()
 local p=check();if not p then return end
 local a=V.store.get('outfit',{});if type(a)~='table' or #a==0 then return notice('احفظ ملابسك أولاً','Save an outfit first') end
 async(function()
  local count=0
  for _,h in ipairs(a) do
   if free()~=p then break end
   if type(h)=='string' and #h==24 and not h:find('[^0-9a-f]') then
    local key=h:gsub('..',function(x)return string.char(tonumber(x,16)) end)
    if V.ped_worn_equip(p,key)==true then count=count+1 end
   end
  end
  V.notify(L('تم تجهيز قطع الملابس: ','Clothing pieces equipped: ')..count..'/'..#a)
 end)
end
local function point(p) return get('ENTITY::GET_ENTITY_COORDS',p,true) end
local function validPos(v)
 return type(v)=='table' and type(v.x)=='number' and type(v.y)=='number' and type(v.z)=='number' and math.abs(v.x)<100000 and math.abs(v.y)<100000 and math.abs(v.z)<100000
end
local function teleport(v)
 local p=check();if not p or not validPos(v) then return status(false) end
 if car(p) then return notice('انزل من السيارة قبل الانتقال','Exit vehicle before teleporting') end
 local before=point(p)
 if call('ENTITY::SET_ENTITY_COORDS_NO_OFFSET',p,v,false,false,false,0.0) then lastPos=before;status(true) else status(false) end
end
local function savePos()
 local p=check();local v=p and point(p);if not validPos(v) then return status(false) end
 places[tostring(selectedPlace)]=v;V.store.set('places',places);status(true)
end
local function reset()
 local p=effectPed
 if p and get('ENTITY::DOES_ENTITY_EXIST',p)~=true then p=nil end
 for k in pairs(flags) do flags[k]=false end
 for k in pairs(hud) do hud[k]=false end
 if p then
  for _,n in ipairs({'ENTITY::SET_ENTITY_INVINCIBLE','FREEZE_ENTITY_POSITION','WEAPON::SET_PED_INFINITE_AMMO_CLIP'}) do
   if n=='FREEZE_ENTITY_POSITION' then n='ENTITY::'..n end
   if original[n] then call(n,p,false) end;original[n]=nil
  end
  if original.ragdoll then call('PED::SET_PED_CAN_RAGDOLL',p,true);original.ragdoll=nil end
  if original.invisible then call('ENTITY::SET_ENTITY_VISIBLE',p,true);original.invisible=nil end
 end
 effectPed=nil
 if original.time then call('MISC::SET_TIME_SCALE',1.0);original.time=nil end
 if original.clock then call('CLOCK::PAUSE_CLOCK',false,false);original.clock=nil end
end
local function maintain(p)
 if effectPed and effectPed~=p then reset() end
 effectPed=p
 local function state(key,n,on,off)
  if flags[key] and p then if call(n,p,on) then original[n]=true end
  elseif original[n] and p then call(n,p,off);original[n]=nil end
 end
 state('god','ENTITY::SET_ENTITY_INVINCIBLE',true,false)
 state('freeze','ENTITY::FREEZE_ENTITY_POSITION',true,false)
 state('ammo','WEAPON::SET_PED_INFINITE_AMMO_CLIP',true,false)
 if flags.police and p then call('PLAYER::CLEAR_PLAYER_WANTED_LEVEL',p) end
 if flags.ragdoll and p then if call('PED::SET_PED_CAN_RAGDOLL',p,false) then original.ragdoll=true end
 elseif original.ragdoll and p then call('PED::SET_PED_CAN_RAGDOLL',p,true);original.ragdoll=nil end
 if flags.invisible and p then if call('ENTITY::SET_ENTITY_VISIBLE',p,false) then original.invisible=true end
 elseif original.invisible and p then call('ENTITY::SET_ENTITY_VISIBLE',p,true);original.invisible=nil end
end
local pages={}
pages.home=function() return {
 btn('البحث','Search',function()
  V.ask_text(L('اسم القسم بالإنكليزي','Section name'),'',
   function(q) q=q:lower();local map={player='player',vehicles='vehicles',weapons='weapons',world='world',teleport='teleport',partner='partner',missions='missions',tools='tools',display='display',settings='settings',body='appearance',clothes='appearance',nightlife='nightlife'}
    if map[q] then go(map[q]) else notice('القسم غير موجود','Section not found') end
   end)
 end),
 link('اللاعب','Player','player'),link('المركبات','Vehicles','vehicles'),link('الأسلحة','Weapons','weapons'),link('العالم','World','world'),link('الانتقال السريع','Teleport','teleport'),link('الشريك','Partner','partner'),link('المهام','Missions','missions'),link('الأدوات','Tools','tools'),link('العرض','Display','display'),link('الإعدادات','Settings','settings'),link('مشاريع إبرا','IBRA Nightlife','nightlife')
} end
pages.player=function() return {
 switch('الحماية من الضرر','Invulnerability',flags,'god'),switch('إزالة مطاردة الشرطة','Clear wanted continuously',flags,'police'),
 btn('إزالة المطاردة الآن','Clear wanted now',function() own('PLAYER::CLEAR_PLAYER_WANTED_LEVEL') end),
 btn('استعادة الصحة','Restore health',function() local p=check();if p then local h=get('ENTITY::GET_ENTITY_MAX_HEALTH',p,false);if type(h)=='number' then status(call('ENTITY::SET_ENTITY_HEALTH',p,h,nil,false,false)) end end end),
 btn('تنظيف الشخصية','Clean appearance',function() own('PED::CLEAR_PED_BLOOD_DAMAGE') end),
 link('الجسم والملابس','Body and clothing','appearance'),link('السجل الجنائي','Criminal profile','unavailable'),link('الحركات','Animations','unavailable'),link('التدريب','Training','unavailable'),link('العناصر','Items','unavailable'),link('الحركة','Movement','movement'),link('الدفاعات','Defenses','defenses'),link('الأموال','Money','money')
} end
pages.appearance=function() return {btn('محرر الجسم التفصيلي','Detailed body editor',refreshBody),btn('الملابس الحالية','Current clothing',getClothes),btn('حفظ طقم الملابس','Save outfit',saveLook),btn('استعادة طقم الملابس','Restore outfit',applyLook),btn('العودة إلى الشخصية الأصلية','Return to your own character',function() if check() then status(V.back_to_own()==true) end end)} end
local known={}
for _,pair in ipairs({{'body_fat','دهون الجسم'},{'body_muscle','عضلات الجسم'},{'height','الطول'},{'waist','الخصر'},{'hips','الورك'},{'thighs','الفخذان'},{'arms','الذراعان'},{'shoulders','الكتفان'},{'torso','الجذع'},{'abdomen','البطن'},{'chest','الصدر'},{'back','الظهر'},{'calves','الساقان'},{'neck','الرقبة'}}) do known[V.joaat(pair[1])]=pair end
pages.body=function()
 local r={btn('استعادة القيم الأصلية','Restore original values',function() local p=check();if p then resetBody(p) end end)}
 for _,b in ipairs(bodyRows) do local pair=known[b.id];local hex=string.format('%08X',b.id);r[#r+1]=setting(pair and pair[2] or ('خاصية '..hex),pair and pair[1] or ('Control '..hex),function()return string.format('%.1f',b.value)end,function(d)bodyChange(b,d)end) end
 return r
end
pages.wardrobe=function()
 local r={}
 for i,w in ipairs(worn) do r[#r+1]=btn('قطعة '..i..' | '..string.format('%08X',w.item),'Piece '..i..' | '..string.format('%08X',w.item),function()
  local p=check();if p and w.key then async(function()status(V.ped_worn_equip(p,w.key)==true)end) end
 end) end
 if #r==0 then r[1]={ar='لا توجد قطع مقروءة',en='No readable clothing'} end
 return r
end
pages.movement=function() return {switch('منع السقوط','Prevent ragdoll',flags,'ragdoll'),switch('تثبيت الشخصية','Freeze character',flags,'freeze')} end
pages.defenses=function() return {switch('الحماية من الضرر','Invulnerability',flags,'god'),switch('إخفاء الشخصية','Invisible',flags,'invisible')} end
pages.money=function() return {{ar='ربط المحفظة بحاجة لاختبار مستقل',en='Wallet bridge requires a separate live test'}} end
pages.vehicles=function() return {btn('إصلاح السيارة','Repair vehicle',function()vehicle('VEHICLE::SET_VEHICLE_FIXED')end),btn('تنظيف السيارة','Wash vehicle',function()vehicle('VEHICLE::SET_VEHICLE_DIRT_LEVEL',0.0)end),btn('تشغيل المحرك','Start engine',function()vehicle('VEHICLE::SET_VEHICLE_ENGINE_ON',true,false,false)end),btn('إطفاء المحرك','Stop engine',function()vehicle('VEHICLE::SET_VEHICLE_ENGINE_ON',false,false,false)end),link('الراديو','Radio','unavailable'),link('القطع والتعديل','Parts and customisation','unavailable'),link('المركبات المحفوظة','Saved vehicles','unavailable'),link('استدعاء مركبة','Spawn vehicle','spawn'),link('الأداء','Performance','unavailable')} end
pages.spawn=function()
 local r={}
 for _,m in ipairs({'banshee','comet','sultan','buffalo'}) do r[#r+1]=btn(m,m,function()
  local p=check();if not p then return end;local at=point(p);if not validPos(at) then return status(false) end
  local hash,kind=V.find_model(m);if not hash or kind~='vehicle' then return status(false) end
  async(function() if free()~=p then return end; local v=V.spawn_vehicle(hash,{x=at.x+5,y=at.y,z=at.z},0);if v then V.entity_owner(v,'IBRA TRAINER');status(true)else status(false)end end)
 end) end
 return r
end
pages.weapons=function() return {switch('ذخيرة مخزن غير محدودة','Unlimited magazine',flags,'ammo'),btn('مسدس','Pistol',function()local p=check();if p then status(V.give_weapon(p,'weapon_pistol')==true)end end),link('التصويب','Aiming','unavailable'),link('الضرر','Damage','unavailable')} end
pages.world=function() return {setting('الساعة','Hour',function()return string.format('%02d:00',hour)end,function(d)if check()then hour=(hour+d)%24;status(call('CLOCK::SET_CLOCK_TIME',hour,0,0,false)) end end),setting('سرعة الزمن','Game speed',function()return string.format('%.1fx',speed)end,function(d)if check()then speed=math.max(.1,math.min(1,speed+d*.1));if call('MISC::SET_TIME_SCALE',speed)then original.time=true end end end),link('الطقس','Weather','unavailable'),link('السكان','NPCs','unavailable'),link('الشرطة','Police','player'),link('الأجسام','Objects','unavailable'),link('المرور والكثافة','Traffic and population','unavailable')} end
pages.teleport=function() return {setting('خانة الموقع','Location slot',function()return tostring(selectedPlace)end,function(d)selectedPlace=(selectedPlace-1+d)%10+1 end),btn('حفظ الموقع الحالي','Save current location',savePos),btn('انتقال إلى الموقع المحفوظ','Travel to saved location',function()teleport(places[tostring(selectedPlace)])end),btn('التراجع عن آخر انتقال','Undo last teleport',function()teleport(lastPos)end)} end
pages.partner=function()return {{ar='خيارات الشريك غير متاحة بعد',en='Partner controls not yet available'}}end
pages.missions=function()
 return {btn('عرض حالة المهمة','Read mission status',function()local f=V.flow_state();V.notify(f and (L('المهمة: ','Mission: ')..(f.busy and L('نشطة','active') or L('لا توجد','none'))) or L('غير متاحة','Unavailable'))end),{ar='تخطي المهام يحتاج اختباراً على حفظة احتياطية',en='Mission skipping requires a backup-save test'}}
end
pages.tools=function() return {btn('معلومات الإصدار','Version information',function()V.notify('IBRA TRAINER 0.1.0-alpha | ViceHook API '..tostring(V.api))end),btn('تسجيل حالة اللاعب','Log player state',function()local p=player();V.log('IBRA player='..tostring(p)..' coords='..tostring(p and point(p)));status(p~=nil)end)}end
pages.display=function()return {switch('عداد الإطارات','FPS counter',hud,'fps'),switch('الإحداثيات','Coordinates',hud,'coords'),switch('عداد السرعة','Speedometer',hud,'speed'),btn('إيقاف كل المؤشرات','Turn off overlays',function()for k in pairs(hud)do hud[k]=false end end)}end
pages.settings=function()return {setting('اللغة','Language',function()return lang=='ar' and 'العربية' or 'English'end,function()lang=lang=='ar' and 'en' or 'ar';V.store.set('language',lang)end),btn('إعادة ضبط التأثيرات','Reset effects',reset),btn('حول إبرا تراينر','About IBRA Trainer',function()V.notify('IBRA TRAINER | إبراهيم الخزرجي | ibraprogram.netlify.app')end)}end
pages.nightlife=function()return {btn('فتح إدارة المشاريع','Open business manager',function()shut();V.emit('ibra:nightlife:open',{})end)}end
pages.unavailable=function()return {{ar='لم تُنفذ هذه الوظائف بعد',en='These features are not implemented yet'}}end
local pathNames={home={'الرئيسية','Home'},player={'اللاعب','Player'},appearance={'الجسم والملابس','Body and clothing'},body={'محرر تفاصيل الجسم','Body editor'},wardrobe={'الملابس','Wardrobe'},vehicles={'المركبات','Vehicles'},weapons={'الأسلحة','Weapons'},world={'العالم','World'},teleport={'الانتقال السريع','Teleport'},partner={'الشريك','Partner'},missions={'المهام','Missions'},tools={'الأدوات','Tools'},display={'العرض','Display'},settings={'الإعدادات','Settings'},nightlife={'مشاريع إبرا','IBRA Nightlife'},unavailable={'غير متاحة','Unavailable'},movement={'الحركة','Movement'},defenses={'الدفاع','Defenses'},money={'الأموال','Money'},spawn={'استدعاء مركبة','Spawn vehicle'}}
local font=V.font('Segoe UI',600,false) or 0
local ticks=0;local frames=0;local fps=0
V.input_claim({0x73},'IBRA TRAINER F4')
V.on('ibra:trainer:open',function() if not open then toggleMenu() end end)
V.on_frame(function()
 local now=V.ticks();frames=frames+1
 if now-ticks>=1000 then fps=math.floor(frames*1000/math.max(1,now-ticks)+.5);frames=0;ticks=now end
 if V.key_pressed('F4') and not V.asking() then toggleMenu() end
 if open and owner and V.input_is_top(owner) and not V.asking() then
  local list=pages[page]();local n=#list;cursor=math.max(1,math.min(cursor,n))
  if V.key_pressed('UP') then cursor=(cursor-2)%n+1 end
  if V.key_pressed('DOWN') then cursor=cursor%n+1 end
  if V.key_pressed('0x08') or V.key_pressed('0x1B') then back();return end
  local row=list[cursor]
  if row.change and V.key_pressed('LEFT') then row.change(-1) end
  if row.change and V.key_pressed('RIGHT') then row.change(1) end
  if row.run and V.key_pressed('0x0D') then row.run();return end
  local maxRows=13;scroll=math.min(scroll,cursor);if cursor>=scroll+maxRows then scroll=cursor-maxRows+1 end
  local d=V.draw;local x,y,w=.025,.055,.31
  d.rect(x,y,w,.112,0x11172DFA);d.rect(x,y,w,.005,0x00DBE8FF)
  if logo then d.image(logo,x+.012,y+.014,.052,.088,1) end
  d.text('IBRA TRAINER',x+.076,y+.020,.031,0xFFFFFFFF,0,1)
  d.text('IBRA NIGHTLIFE  |  0.1 alpha',x+.076,y+.066,.018,0x00DBE8FF,0,font)
  local names=pathNames[page] or {page,page}
  d.rect(x,y+.112,w,.047,0x252742FA)
  d.text(L(names[1],names[2]),x+w-.012,y+.122,.023,0xFFFFFFFF,2,font)
  for i=scroll,math.min(n,scroll+maxRows-1) do
   local item=list[i];local yy=y+.159+(i-scroll)*.041
   d.rect(x,yy,w,.040,i==cursor and 0x324C6CFA or ((i%2==0)and 0x10172BEA or 0x182037EA))
   if i==cursor then d.rect(x,yy,.004,.040,0xF53087FF) end
   d.text(L(item.ar,item.en),x+w-.011,yy+.007,.021,0xFFFFFFFF,2,font)
   if item.read then d.text(item.read(),x+.012,yy+.008,.019,0x00DCE7FF,0,font) end
  end
  local fy=y+.159+math.min(maxRows,n-scroll+1)*.041
  d.rect(x,fy,w,.045,0x11172DFC);d.text('↑ ↓  |  ← →  |  ENTER  |  BACK  |  F4',x+.012,fy+.010,.018,0xA8DDE8FF,0,font)
 end
 if hud.fps then V.draw.text('FPS '..fps,.97,.035,.022,0xFFFFFFFF,2,font)end
 if hud.coords or hud.speed then
  local p=player();if p then
   if hud.coords then local pos=point(p);if validPos(pos)then V.draw.text(string.format('%.1f / %.1f / %.1f',pos.x,pos.y,pos.z),.97,.071,.02,0xFFFFFFFF,2,font)end end
   if hud.speed then local v=car(p);local s=v and get('ENTITY::GET_ENTITY_SPEED',v);if type(s)=='number'then V.draw.text(string.format('%.0f km/h',s*3.6),.97,.107,.024,0xFFFFFFFF,2,font)end end
  end
 end
end)
V.every(500,function() local p=free();if p then maintain(p) else reset() end end)
V.on_unload(function() shut();reset() end)
V.log('IBRA TRAINER 0.1.0-alpha loaded (F4); original implementation')
