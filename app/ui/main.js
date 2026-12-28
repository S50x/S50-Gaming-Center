const ICON={
 library:'<rect x="3" y="3" width="18" height="18" rx="2"/><path d="M10 8.5v7l6-3.5z"/>',
 dash:'<rect x="3" y="3" width="7" height="9"/><rect x="14" y="3" width="7" height="5"/><rect x="14" y="12" width="7" height="9"/><rect x="3" y="16" width="7" height="5"/>',
 gaming:'<path d="M6 11h4M8 9v4M15 12h.01M18 10h.01"/><path d="M17.3 5H6.7a4 4 0 0 0-4 3.6L2 15a3 3 0 0 0 5.4 2l1.1-1.5h7l1.1 1.5A3 3 0 0 0 22 15l-.7-6.4A4 4 0 0 0 17.3 5z"/>',
 fans:'<circle cx="12" cy="12" r="2"/><path d="M12 10c0-4 1-7 4-7 2 0 3 2 2 4l-4 3M14 12c4 0 7 1 7 4 0 2-2 3-4 2l-3-4M12 14c0 4-1 7-4 7-2 0-3-2-2-4l4-3M10 12c-4 0-7-1-7-4 0-2 2-3 4-2l3 4"/>',
 rgb:'<path d="M9 18h6M10 22h4M12 2a7 7 0 0 0-4 12.7c.6.5 1 1.3 1 2.1V17h6v-.2c0-.8.4-1.6 1-2.1A7 7 0 0 0 12 2z"/>',
 power:'<path d="M13 2 4 14h7l-1 8 9-12h-7z"/>',
 storage:'<ellipse cx="12" cy="5" rx="8" ry="3"/><path d="M4 5v14c0 1.7 3.6 3 8 3s8-1.3 8-3V5M4 12c0 1.7 3.6 3 8 3s8-1.3 8-3"/>',
 sessions:'<path d="M3 12a9 9 0 1 0 3-6.7L3 8"/><path d="M3 3v5h5M12 7v5l3 3"/>',
 settings:'<circle cx="12" cy="12" r="3"/><path d="M19.4 15a1.7 1.7 0 0 0 .3 1.8l.1.1a2 2 0 1 1-2.8 2.8l-.1-.1a1.7 1.7 0 0 0-1.8-.3 1.7 1.7 0 0 0-1 1.5V21a2 2 0 1 1-4 0v-.1a1.7 1.7 0 0 0-1.1-1.5 1.7 1.7 0 0 0-1.8.3l-.1.1a2 2 0 1 1-2.8-2.8l.1-.1a1.7 1.7 0 0 0 .3-1.8 1.7 1.7 0 0 0-1.5-1H3a2 2 0 1 1 0-4h.1a1.7 1.7 0 0 0 1.5-1.1 1.7 1.7 0 0 0-.3-1.8l-.1-.1a2 2 0 1 1 2.8-2.8l.1.1a1.7 1.7 0 0 0 1.8.3H9a1.7 1.7 0 0 0 1-1.5V3a2 2 0 1 1 4 0v.1a1.7 1.7 0 0 0 1 1.5 1.7 1.7 0 0 0 1.8-.3l.1-.1a2 2 0 1 1 2.8 2.8l-.1.1a1.7 1.7 0 0 0-.3 1.8V9a1.7 1.7 0 0 0 1.5 1H21a2 2 0 1 1 0 4h-.1a1.7 1.7 0 0 0-1.5 1z"/>'
};
const PAGES=['dash','library','gaming','fans','power','storage','sessions','settings'];
const FT={
 en:{fanProfile:'Fan profile',temps:'Temperatures',fanList:'Fans',showUnconnected:'Show empty headers',silentTitle:'Auto silent mode',
  silentIdle:'When the PC is idle',silentIdleD:'No mouse or keyboard and low load. Ends the moment you touch the mouse.',
  silentNight:'At night',silentNightD:'Between these times, unless a game or heavy work is running.',silentDim:'Dim the lights too',silentDimD:'Applies once lighting control is added.',
  needAdminT:'Fan control needs administrator mode',needAdminB:'One permission prompt now; after that the app always starts as admin without asking.',enableAdmin:'Enable admin mode',
  presets:{silent:['Silent','Quiet, a bit warmer'],balanced:['Balanced','Everyday'],performance:['Performance','Cooler, louder'],full:['Full speed','Everything 100 %'],bios:['BIOS','The board decides']},
  modes:{profile:'Follow profile',fixed:'Fixed speed',curve:'Custom curve',bios:'BIOS / driver'},
  sources:{auto:'Auto',cpu:'CPU temp',gpu:'GPU temp',max:'Hotter of CPU / GPU'},
  kindT:'What is connected here',kinds:{cpu:'CPU fan',pump:'AIO pump',aio:'Water cooling (pump + fans)',sys:'Case fan',gpu:'Graphics card'},
  st:{active:'Fan control active',idle:'Silent mode — PC idle',night:'Silent mode — night',emergency:'Too hot — all fans at 100 %',bios:'Fans controlled by the BIOS',none:'No controllable fans found'},
  tn:{cpu:'CPU',gpu:'GPU',vrm:'VRM',chipset:'Chipset',system:'System',liquid:'Liquid'},camOpen:'NZXT CAM is open and runs the NZXT fans. Close it to control them here.',notConn:'Not connected',driver:'BIOS / driver',min:'min',floor:'minimum'},
 ar:{fanProfile:'وضع المراوح',temps:'الحرارة',fanList:'المراوح',showUnconnected:'إظهار المنافذ الفاضية',silentTitle:'الوضع الصامت التلقائي',
  silentIdle:'لما يكون الجهاز فاضي',silentIdleD:'ما فيه حركة ماوس أو كيبورد والضغط واطي. يوقف أول ما تلمس الماوس.',
  silentNight:'بالليل',silentNightD:'بين هالوقتين، إلا إذا فيه لعبة أو شغل ثقيل.',silentDim:'خفّف الإضاءة بعد',silentDimD:'يشتغل لما نضيف التحكم بالإضاءة.',
  needAdminT:'التحكم بالمراوح يحتاج وضع المدير',needAdminB:'موافقة وحدة الحين، وبعدها البرنامج يشتغل كمدير دايمًا بدون ما يسألك.',enableAdmin:'تفعيل وضع المدير',
  presets:{silent:['صامت','هادي وأدفى شوي'],balanced:['متوازن','للاستخدام اليومي'],performance:['أداء','أبرد وأعلى صوت'],full:['أقصى سرعة','كل شي 100٪'],bios:['البايوس','اللوحة تقرر']},
  modes:{profile:'حسب الوضع',fixed:'سرعة ثابتة',curve:'منحنى مخصص',bios:'البايوس / التعريف'},
  sources:{auto:'تلقائي',cpu:'حرارة المعالج',gpu:'حرارة الكرت',max:'الأحر من المعالج والكرت'},
  kindT:'وش موصول هنا',kinds:{cpu:'مروحة المعالج',pump:'مضخة التبريد المائي',aio:'تبريد مائي (مضخة + مراوح)',sys:'مروحة الكيسة',gpu:'كرت الشاشة'},
  st:{active:'التحكم بالمراوح شغال',idle:'الوضع الصامت — الجهاز فاضي',night:'الوضع الصامت — الليل',emergency:'الحرارة عالية — كل المراوح 100٪',bios:'المراوح بيد البايوس',none:'ما لقيت مراوح أقدر أتحكم فيها'},
  tn:{cpu:'المعالج',gpu:'الكرت',vrm:'VRM',chipset:'الشيبست',system:'اللوحة',liquid:'السائل'},camOpen:'برنامج NZXT CAM مفتوح وماسك مراوح NZXT. اقفله عشان تتحكم فيها من هنا.',notConn:'مو موصولة',driver:'البايوس / التعريف',min:'دقيقة',floor:'الحد الأدنى'}};
const GT={
 en:{gNone:'No game running',gIdleT:'Start a game and it shows up here by itself. FPS appears a few seconds later.',gNoPm:'PresentMon is missing from app\\presentmon, so FPS can’t be read.',gNoAdmin:'Turn on admin mode from the Fans page to read FPS.',
  gLow:'1 % low',gMs:'Frame time',gBusy:'GPU busy',gWait:'Measuring…',gBack:'The game is in the background. The verdict comes back when you return to it.',
  gAdv:{gpu:['Limited by the graphics card','Lower the graphics settings or resolution, or turn on DLSS, to get more FPS.'],
   cpu:['Limited by the CPU or the game engine','Lower graphics won’t help. Raise resolution or quality for free, or lower crowds, physics and view distance.'],
   cap:['Held by an FPS limit','V-Sync or a frame limiter is holding it here. The hardware has room to spare.']},
  gMode:'Gaming mode',gOn:'Turn on by itself when a game starts',gOnD:'Everything goes back when you close the game.',
  gOv:'Show the overlay in games',gOvD:'Ctrl+Shift+O turns it off, and it stays off until you turn it on. Clicks always pass through to the game. Hidden in exclusive fullscreen; use borderless.',
  gWhen:'When to show it',gWhenD:'Always, or only during the bottleneck you pick: it appears after 3 seconds and leaves 10 seconds after it ends. A heat warning always shows.',
  gWhens:{always:'Always',cpu:'Only when the CPU is the limit',gpu:'Only when the graphics card is the limit',hw:'When either of them is the limit',cap:'Only at an FPS limit (CAP)'},
  gPow:'Power plan',gPowD:'Switches Balanced or Power saver to High performance. A faster plan is left as it is.',
  gFans:'Fan profile while playing',gFansD:'Your usual profile returns afterwards.',keep:'Don’t change',
  gClose:'Close these apps while playing',gCloseD:'Picked apps are closed when a game starts and reopened after it. An app that asks about unsaved work is left open.',gLoad:'Looking at running apps…',
  gList:'Games',gListD:'A game wasn’t recognised? Open it once, come back here and add it.',gAdd:'It’s a game',gNot:'Not a game',gUndo:'Remove',gAdded:'Added by you',gIgn:'Not treated as a game',gRec:'Recently in front',
  gpPlan:'High performance plan',gpFans:'Fans',gpClosed:'Closed',gFanNote:'Gaming mode is using'},
 ar:{gNone:'ما فيه لعبة شغالة',gIdleT:'شغّل أي لعبة وتطلع هنا لحالها. الـ FPS يظهر بعد كم ثانية.',gNoPm:'أداة PresentMon ناقصة من app\\presentmon، فما أقدر أقرأ الـ FPS.',gNoAdmin:'فعّل وضع المدير من صفحة المراوح عشان أقرأ الـ FPS.',
  gLow:'أقل 1٪',gMs:'زمن الفريم',gBusy:'انشغال الكرت',gWait:'جاري القياس…',gBack:'اللعبة بالخلفية. يرجع الحكم لما ترجع لها.',
  gAdv:{gpu:['محدودة بكرت الشاشة','نزّل إعدادات الرسوميات أو الدقة، أو فعّل DLSS، عشان يزيد الـ FPS.'],
   cpu:['محدودة بالمعالج أو محرك اللعبة','تنزيل الرسوميات ما يفيد. ارفع الدقة أو الجودة ببلاش، أو نزّل الزحمة والفيزياء ومسافة الرؤية.'],
   cap:['محدودة بحد FPS','الـ V-Sync أو محدد الفريمات ماسكها هنا. الجهاز عنده مجال زيادة.']},
  gMode:'وضع القيمنق',gOn:'يشتغل لحاله لما تفتح لعبة',gOnD:'كل شي يرجع مثل ما كان لما تقفلها.',
  gOv:'إظهار الشاشة العائمة في الألعاب',gOvD:'Ctrl+Shift+O يطفيها، وتبقى طافية لين تشغلها أنت. الضغطات دايمًا تعدّي للعبة. ما تظهر في الـ Fullscreen الحصري؛ استخدم Borderless.',
  gWhen:'متى تظهر',gWhenD:'دايمًا، أو بس وقت الـ bottleneck اللي تختاره: تظهر بعد 3 ثواني، وتختفي بعد ما يروح بـ 10 ثواني. تنبيه الحرارة يظهر دايمًا.',
  gWhens:{always:'دايمًا',cpu:'بس إذا المعالج هو السبب',gpu:'بس إذا كرت الشاشة هو السبب',hw:'إذا المعالج أو الكرت هو السبب',cap:'بس عند حد الـ FPS (CAP)'},
  gPow:'خطة الطاقة',gPowD:'يحوّل المتوازن أو التوفير إلى الأداء العالي. لو خطتك أسرع، يخليها مثل ما هي.',
  gFans:'وضع المراوح وقت اللعب',gFansD:'يرجع وضعك العادي بعدها.',keep:'لا تغيّر شي',
  gClose:'اقفل هالبرامج وقت اللعب',gCloseD:'البرامج اللي تختارها تنقفل مع بداية اللعبة وترجع تفتح بعدها. لو برنامج سألك عن شغل ما انحفظ، يخليه مفتوح.',gLoad:'أشوف البرامج الشغالة…',
  gList:'الألعاب',gListD:'لعبة ما تعرّف عليها؟ افتحها مرة، وارجع هنا وأضفها.',gAdd:'هذي لعبة',gNot:'مو لعبة',gUndo:'شيل',gAdded:'أضفتها أنت',gIgn:'ما تنحسب لعبة',gRec:'كانت قدامك قبل شوي',
  gpPlan:'خطة الأداء العالي',gpFans:'المراوح',gpClosed:'انقفل',gFanNote:'وضع القيمنق مشغّل'}};
const T={
 en:{tagline:'Gaming center',sensors:'Sensor source',dash:'Dashboard',library:'My games',gaming:'Gaming',fans:'Fans',rgb:'Lighting',power:'Power',storage:'Storage',sessions:'Sessions',settings:'Settings',
  cpu:'CPU',gpu:'GPU',ram:'RAM',network:'Network',ping:'Ping',temp:'Temperature',clock:'Clock',power_:'Power',fan:'Fan',load:'Load',topProcs:'Top processes',end:'End',endQ:'Sure?',endD:'Ends the program. Unsaved work in it is lost.',ended:'Ended',endNo:'Could not end',endAdm:'. Turn on administrator mode and try again.',more:'Show more',less:'Show less',ramCol:'RAM',
  needHwTitle:'CPU temperature and board fans need a sensor source',needHw:{admin:'They can only be read in administrator mode.',pawnio:'They need PawnIO, a small free driver. Install it, then close S50 from its icon next to the clock and open it again.',restart:'PawnIO is installed. Close S50 from its icon next to the clock and open it again.'},getPawn:'Get PawnIO',
  general:'General',language:'Language',languageD:'Interface language and direction',startup:'Start with Windows',startupD:'Starts in the tray when you sign in',
  overlay:'Floating overlay',ovShow:'Show overlay',ovPos:'Position',ovLayout:'Layout',ovOpacity:'Background opacity',ovScale:'Size',ovLock:'Lock in place',ovLockD:'Clicks pass through to the game',ovItems:'Shown values',
  about:'About',soonBody:'This page is being built.',phase:'Phase',
  pos:{tl:'Top left',tc:'Top centre',tr:'Top right',bl:'Bottom left',bc:'Bottom centre',br:'Bottom right',custom:'Where I dragged it'},layout:{horizontal:'Horizontal',vertical:'Vertical'},
  items:{'game.fps':'FPS','game.low':'1 % low','game.ms':'Frame time','game.limit':'Limited by','cpu.temp':'CPU temp','cpu.load':'CPU load','cpu.clock':'CPU clock','cpu.power':'CPU power','gpu.temp':'GPU temp','gpu.load':'GPU load','gpu.clock':'GPU clock','gpu.power':'GPU power','gpu.vram':'VRAM','ram.used':'RAM used','ram.load':'RAM load','net.ping':'Ping','sys.time':'Time'},
  none:'Not set up yet'},
 ar:{tagline:'مركز القيمنق',sensors:'مصدر الحساسات',dash:'لوحة المعلومات',library:'ألعابي',gaming:'القيمنق',fans:'المراوح',rgb:'الإضاءة',power:'الطاقة',storage:'التخزين',sessions:'الجلسات',settings:'الإعدادات',
  cpu:'المعالج',gpu:'كرت الشاشة',ram:'الرام',network:'الشبكة',ping:'البنق',temp:'الحرارة',clock:'التردد',power_:'الواط',fan:'المروحة',load:'الضغط',topProcs:'البرامج الأكثر استهلاكًا',end:'إنهاء',endQ:'متأكد؟',endD:'يقفل البرنامج، وأي شغل ما انحفظ فيه يضيع.',ended:'تم إنهاء',endNo:'ما قدرت أنهي',endAdm:'. فعّل وضع المدير وجرّب من جديد.',more:'عرض المزيد',less:'عرض أقل',ramCol:'الرام',
  needHwTitle:'حرارة المعالج ومراوح اللوحة تحتاج مصدر حساسات',needHw:{admin:'ما تنقرأ إلا في وضع المدير.',pawnio:'تحتاج PawnIO، تعريف صغير ومجاني. ثبّته، وبعدها اقفل S50 من أيقونته جنب الساعة وافتحه من جديد.',restart:'تعريف PawnIO مثبّت. اقفل S50 من أيقونته جنب الساعة وافتحه من جديد.'},getPawn:'تنزيل PawnIO',
  general:'عام',language:'اللغة',languageD:'لغة الواجهة واتجاهها',startup:'التشغيل مع ويندوز',startupD:'يشتغل جنب الساعة أول ما تسجّل دخول',
  overlay:'الشاشة العائمة',ovShow:'إظهار الشاشة العائمة',ovPos:'المكان',ovLayout:'الترتيب',ovOpacity:'شفافية الخلفية',ovScale:'الحجم',ovLock:'تثبيت المكان',ovLockD:'الضغطات تعدّي للعبة',ovItems:'القيم المعروضة',
  about:'عن البرنامج',soonBody:'هذي الصفحة قيد البناء.',phase:'المرحلة',
  pos:{tl:'أعلى اليسار',tc:'أعلى الوسط',tr:'أعلى اليمين',bl:'أسفل اليسار',bc:'أسفل الوسط',br:'أسفل اليمين',custom:'المكان اللي سحبته له'},layout:{horizontal:'أفقي',vertical:'عمودي'},
  items:{'game.fps':'FPS','game.low':'أقل 1٪','game.ms':'زمن الفريم','game.limit':'محدود بـ','cpu.temp':'حرارة المعالج','cpu.load':'ضغط المعالج','cpu.clock':'تردد المعالج','cpu.power':'واط المعالج','gpu.temp':'حرارة الكرت','gpu.load':'ضغط الكرت','gpu.clock':'تردد الكرت','gpu.power':'واط الكرت','gpu.vram':'VRAM','ram.used':'الرام المستخدم','ram.load':'ضغط الرام','net.ping':'البنق','sys.time':'الساعة'},
  none:'ما تجهّز للحين'}
};
Object.keys(FT).forEach(l=>Object.assign(T[l],FT[l],GT[l]));   // fan + gaming page strings
const $=id=>document.getElementById(id);
let lang='en',page='dash',cfg=null,state=null,sortKey='cpu';
const send=o=>window.chrome&&chrome.webview&&chrome.webview.postMessage(JSON.stringify(o));
const t=k=>T[lang][k]??k;
// live values: touch the page only when something changed, so the window is not redrawn for nothing
const put=(el,html)=>{if(el._html!==html){el._html=html;el.innerHTML=html}};
const txt=(id,v)=>{const e=$(id);v=String(v);if(e._txt!==v){e._txt=v;e.textContent=v}};

// nav
$('nav').innerHTML=PAGES.map(p=>`<button class="nav" data-p="${p}"><svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round">${ICON[p]}</svg><span data-t="${p}"></span></button>`).join('');
document.querySelectorAll('.nav').forEach(b=>b.onclick=()=>go(b.dataset.p));
function go(p){if(!PAGES.includes(p))return;page=p;document.querySelectorAll('.nav').forEach(b=>b.classList.toggle('on',b.dataset.p===p));
  PAGES.forEach(x=>$('p-'+x).classList.toggle('hidden',x!==p));$('title').textContent=t(p);hideTip();
  if(p==='fans')fanKey='';if(p==='gaming'){gKey='';send({cmd:'apps'})}
  if(OPEN[p])OPEN[p]();if(state)renderPage(state)}

// language
function setLang(l,save){lang=l==='ar'?'ar':'en';document.documentElement.lang=lang;document.documentElement.dir=lang==='ar'?'rtl':'ltr';
  document.querySelectorAll('[data-t]').forEach(e=>e.textContent=t(e.dataset.t==='power'&&e.closest('.kv')?'power_':e.dataset.t));
  $('lAr').classList.toggle('on',lang==='ar');$('lEn').classList.toggle('on',lang==='en');
  document.querySelectorAll('[data-lang]').forEach(b=>b.classList.toggle('on',b.dataset.lang===lang));
  go(page);renderSettings();renderAlertCfg();if(save)send({cmd:'lang',v:lang})}
$('lAr').onclick=()=>setLang('ar',1);$('lEn').onclick=()=>setLang('en',1);
document.querySelectorAll('[data-lang]').forEach(b=>b.onclick=()=>setLang(b.dataset.lang,1));

// gauges: 270° arc
function gauge(svg,pct,color,label,sub){const C=2*Math.PI*40,arc=C*.75,v=Math.max(0,Math.min(100,pct||0));
  put(svg,`<circle cx="50" cy="50" r="40" fill="none" stroke="rgba(255,255,255,.09)" stroke-width="7" stroke-dasharray="${arc} ${C}" transform="rotate(135 50 50)"/>
  <circle cx="50" cy="50" r="40" fill="none" stroke="${color}" stroke-width="7" stroke-dasharray="${arc*v/100} ${C}" transform="rotate(135 50 50)"/>
  <text x="50" y="55" text-anchor="middle" fill="#fff" font-size="21" font-weight="300">${ltr(label)}</text>
  <text x="50" y="82" text-anchor="middle" fill="#b4bac3" font-size="9.5">${ltr(sub)}</text>`)}
const ltr=s=>/\d/.test(s)?'⁦'+s+'⁩':s;   // isolate numbers so "12.9 / 31 GB" keeps its order in RTL
const pctOf=(v,max)=>v==null?0:Math.min(100,v/max*100);
function setBar(id,p){const e=$(id),w=Math.round(Math.max(0,Math.min(100,p||0)))+'%';if(e._w!==w){e._w=w;e.style.width=w}}
const tCol=v=>v==null?'':v>=85?'var(--bad)':v>=70?'var(--warn)':'';
function rate(b){if(b>=1048576)return[(b/1048576).toFixed(1),'MB/s'];if(b>=1024)return[Math.round(b/1024),'KB/s'];return[Math.round(b),'B/s']}
function gb(v){return v>=1000?(v/1024).toFixed(1)+' TB':Math.round(v)+' GB'}

function render(s){
  const c=s.cpu||{},g=s.gpu||{},r=s.ram||{},n=s.net||{};
  txt('cpuName',c.name||'');txt('gpuName',g.name||'');
  gauge($('gCpu'),c.load,'var(--amd)',Math.round(c.load||0)+'%',t('load'));
  setBar('bCpuT',c.temp);txt('vCpuT',c.temp!=null?c.temp+'°':'—');$('vCpuT').style.color=tCol(c.temp);
  setBar('bCpuC',pctOf(c.clock,c.maxClock));txt('vCpuC',c.clock?c.clock+' MHz':'—');
  setBar('bCpuP',pctOf(c.power,/Intel/.test(c.name)?253:162));txt('vCpuP',c.power!=null?c.power+' W':'—');
  setBar('bCpuF',pctOf(c.fan,2500));txt('vCpuF',c.fan!=null?c.fan+' RPM':'—');
  gauge($('gGpu'),g.load,'var(--nv)',(g.load??0)+'%',t('load'));
  setBar('bGpuT',g.temp);txt('vGpuT',g.temp!=null?g.temp+'°':'—');$('vGpuT').style.color=tCol(g.temp);
  setBar('bGpuC',pctOf(g.clock,g.maxClock));txt('vGpuC',g.clock!=null?g.clock+' MHz':'—');
  setBar('bGpuP',pctOf(g.power,g.powerLimit||285));txt('vGpuP',g.power!=null?g.power+' / '+(g.powerLimit||'—')+' W':'—');
  setBar('bGpuF',g.fan);txt('vGpuF',g.fan!=null?g.fan+'%':'—');
  gauge($('gRam'),r.load,'var(--msi)',(r.load??0)+'%',(r.used??0)+' / '+Math.round(r.total||0)+' GB');
  txt('ramInfo',[r.type,r.speed?r.speed+' MT/s':''].filter(Boolean).join(' · '));
  txt('vVram',g.vramUsed!=null?g.vramUsed+' / '+g.vramTotal+' GB':'—');
  const u=rate(n.up||0),d=rate(n.down||0);txt('vUp',u[0]);txt('uUp',u[1]);txt('vDown',d[0]);txt('uDown',d[1]);
  txt('vPing',n.ping>=0?n.ping+' ms':'—');
  put($('disks'),(s.disks||[]).map(k=>`<div class="disk"><span class="l">${k.name}</span><div class="dbar"><i style="width:${k.used/k.total*100}%"></i><span>${gb(k.used)} / ${gb(k.total)}</span></div></div>`).join(''));
  const fans=(s.fans||[]).filter(f=>f.rpm>0);   // 0 RPM = empty header on the board
  $('fansCard').classList.toggle('hidden',!fans.length);
  put($('fans'),fans.map(f=>`<div class="fan"><span class="dim">${esc(f.name)}</span><b>${f.rpm} <span class="dim" style="font-size:11px">RPM</span></b></div>`).join(''));
  txt('srcName',s.hwSource||t('none'));
  const need=s.need||'';$('hwNotice').classList.toggle('hidden',!need);
  if(need){txt('needHwText',t('needHw')[need]);txt('needHwBtn',need==='admin'?t('enableAdmin'):t('getPawn'));$('needHwBtn').classList.toggle('hidden',need==='restart');$('needHwBtn').onclick=()=>send({cmd:need==='admin'?'elevate':'pawnio'})}
  const ps=(s.procs||[]).slice().sort((a,b)=>b[sortKey]-a[sortKey]).slice(0,allProcs?30:8);
  txt('procMore',t(allProcs?'less':'more'));
  if(!sure)put($('procs'),   // the rows stand still while one asks to be sure
    ps.map(p=>`<tr><td>${esc(p.name)}</td><td class="n">${p.cpu}%</td><td class="n">${p.gpu}%</td><td class="n">${p.ram>=1024?(p.ram/1024).toFixed(1)+' GB':p.ram+' MB'}</td><td class="act">${p.end?`<button class="btn ghost" data-end="${esc(p.name)}" title="${esc(t('endD'))}">${t('end')}</button>`:''}</td></tr>`).join(''));
  document.querySelectorAll('th[data-sort]').forEach(h=>h.classList.toggle('sorted',h.dataset.sort===sortKey));
}
const esc=s=>String(s).replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
// End: the first click asks, the second one within 4 s does it
let sure='',sureT=0,allProcs=false;
const unsure=()=>{clearTimeout(sureT);sure='';document.querySelectorAll('.sure').forEach(b=>{b.classList.remove('sure');b.textContent=t('end')})};
$('procs').onclick=e=>{const b=e.target.closest('[data-end]');if(!b)return;const n=b.dataset.end;
  if(sure===n){unsure();b.disabled=true;send({cmd:'end',v:n});return}
  unsure();sure=n;b.classList.add('sure');b.textContent=t('endQ');sureT=setTimeout(unsure,4000)};
$('procMore').onclick=()=>{unsure();allProcs=!allProcs;state&&render(state)};
function ended(m){$('procMsg').textContent=(m.ok?t('ended'):t('endNo'))+' '+m.name+(m.ok||(state&&state.fanCtl&&state.fanCtl.admin)?'':t('endAdm'));
  document.querySelectorAll('#procs [data-end]').forEach(b=>b.disabled=false);setTimeout(()=>$('procMsg').textContent='',6000)}
document.querySelectorAll('th[data-sort]').forEach(h=>h.onclick=()=>{sortKey=h.dataset.sort;state&&render(state)});

// ---------------------------------------------------------------- fans
let fanKey='',dragging=false;
const DEF_CURVE=[[40,30],[60,45],[75,70],[85,100]];
const fanSend=v=>send({cmd:'fans',v});
function fanCfg(){return (cfg&&cfg.fans)||{}}
function chCfg(id){const c=fanCfg().channels||{};return c[id]||{}}
function setChLocal(id,set){const f=cfg.fans=cfg.fans||{};f.channels=f.channels||{};f.channels[id]=Object.assign({},f.channels[id]||{},set)}
function renderFans(s){
  const fc=s.fanCtl||{},chans=fc.channels||[],showAll=$('showAll').checked;
  $('fanAdmin').classList.toggle('hidden',!!fc.admin);
  const preset=(fanCfg().preset)||fc.preset||'balanced';
  put($('presets'),Object.entries(t('presets')).map(([k,[n,d]])=>`<button class="preset ${preset===k?'on':''}" data-k="${k}"><b>${n}</b><small>${d}</small></button>`).join(''));
  document.querySelectorAll('.preset').forEach(b=>b.onclick=()=>{cfg.fans=Object.assign(fanCfg(),{preset:b.dataset.k});fanSend({preset:b.dataset.k});renderFans(state)});
  const st=t('st'),pills=[];
  if(fc.emergency)pills.push(`<span class="pill bad">${st.emergency}</span>`);
  if(fc.silent)pills.push(`<span class="pill warn">${st[fc.silent]}</span>`);
  if(fc.gameFans)pills.push(`<span class="pill warn">${t('gFanNote')}: ${t('presets')[fc.gameFans][0]}</span>`);
  if(fc.cam)pills.push(`<span class="pill warn">${t('camOpen')}</span>`);
  if(!fc.available)pills.push(`<span class="pill">${st.none}</span>`);
  else if(preset==='bios')pills.push(`<span class="pill">${st.bios}</span>`);
  else pills.push(`<span class="pill ok">${st.active}</span>`);
  put($('fanStatus'),pills.join(''));
  const tp=Object.assign({cpu:(s.cpu||{}).temp,gpu:(s.gpu||{}).temp},fc.temps||{}),tn=t('tn');
  put($('fanTemps'),['cpu','gpu','vrm','chipset','system','liquid'].filter(k=>k!=='liquid'||tp[k]!=null).map(k=>`<div><span class="dim">${tn[k]}</span><b style="color:${tCol(tp[k])}">${tp[k]!=null?Math.round(tp[k])+'°':'—'}</b></div>`).join(''));
  const vis=chans.filter(c=>showAll||c.connected);
  const key=lang+'|'+showAll+'|'+vis.map(c=>c.id+':'+(chCfg(c.id).mode||c.mode)+c.kind+c.connected).join(',');
  if(key!==fanKey&&!dragging){fanKey=key;buildChannels(vis)}
  vis.forEach(c=>{const row=document.querySelector(`.ch[data-id="${CSS.escape(c.id)}"]`);if(!row)return;
    row.querySelector('.rpm').innerHTML=c.rpm!=null?`${c.rpm} <span>RPM</span>`:'—';
    const pct=c.target??c.pct;row.querySelector('.pctbar i').style.width=(pct||0)+'%';
    row.querySelector('.pctv').textContent=c.target!=null?Math.round(c.target)+'%':(c.pct!=null?Math.round(c.pct)+'% · ':'')+(c.locked?'NZXT CAM':t('driver'));
    const cv=row.querySelector('svg.curve');if(cv&&!dragging)drawCurve(cv,c);});
  // silent settings
  const q=fanCfg().silent||{};
  sw('swIdle',q.idle!==false);sw('swNight',!!q.night);
  if(document.activeElement!==$('idleMin'))$('idleMin').innerHTML=[5,10,15,20,30,60].map(m=>`<option value="${m}" ${(q.idleMin||10)==m?'selected':''}>${m} ${t('min')}</option>`).join('');
  if(document.activeElement!==$('nFrom'))$('nFrom').value=q.from||'00:00';
  if(document.activeElement!==$('nTo'))$('nTo').value=q.to||'08:00';
}
function buildChannels(vis){
  const modes=t('modes'),srcs=t('sources'),kinds=t('kinds');
  $('chList').innerHTML=vis.map(c=>{const cc=chCfg(c.id),mode=cc.mode||c.mode||'profile',color=c.kind==='gpu'?'var(--nv)':c.kind==='cpu'||c.kind==='pump'||c.kind==='aio'?'var(--amd)':'var(--msi)';
    return `<div class="ch" data-id="${esc(c.id)}"><div class="chHead">
      <div class="nm"><b>${esc(c.name)}</b><small>${c.found==='gpu'||c.found==='pump'?kinds[c.kind]:`<select class="kind" title="${t('kindT')}" aria-label="${t('kindT')}">${['sys','cpu','pump','aio'].map(k=>`<option value="${k}" ${c.kind===k?'selected':''}>${kinds[k]}</option>`).join('')}</select>`}${c.connected?'':' · '+t('notConn')}</small></div>
      <div class="rpm">—</div>
      <div><div class="pctbar"><i style="background:${color}"></i></div><div class="kv"><span class="pctv"></span><span class="dim">${t('floor')} ${c.floor}%</span></div></div>
      <select class="mode">${Object.entries(modes).map(([k,v])=>`<option value="${k}" ${mode===k?'selected':''}>${v}</option>`).join('')}</select></div>
      <div class="chBody ${mode==='fixed'||mode==='curve'?'':'hidden'}">
      ${mode==='fixed'?`<input type="range" class="fx" min="${+c.floor}" max="100" step="5" value="${Math.max(c.floor,cc.fixed??c.fixed??50)}"><b class="fxv">${Math.max(c.floor,cc.fixed??c.fixed??50)}%</b>`:''}
      ${mode==='curve'?`<svg class="curve" viewBox="0 0 340 170" width="340" height="170"></svg><div><div class="dim" style="margin-bottom:4px">${t('temps')}</div><select class="src">${Object.entries(srcs).map(([k,v])=>`<option value="${k}" ${(cc.source||c.source||'auto')===k?'selected':''}>${v}</option>`).join('')}</select></div>`:''}
      </div></div>`}).join('');
  document.querySelectorAll('.ch').forEach(row=>{const id=row.dataset.id,c=vis.find(x=>x.id===id);
    row.querySelector('.mode').onchange=e=>{const set={mode:e.target.value};if(set.mode==='curve'&&!chCfg(id).curve)set.curve=DEF_CURVE;setChLocal(id,set);fanSend({channel:id,set});fanKey='';renderFans(state)};
    const kd=row.querySelector('.kind');if(kd)kd.onchange=()=>{setChLocal(id,{kind:kd.value});fanSend({channel:id,set:{kind:kd.value}})};
    const fx=row.querySelector('.fx');if(fx){fx.oninput=()=>row.querySelector('.fxv').textContent=fx.value+'%';fx.onchange=()=>{setChLocal(id,{fixed:+fx.value});fanSend({channel:id,set:{fixed:+fx.value}})}}
    const src=row.querySelector('.src');if(src)src.onchange=()=>{setChLocal(id,{source:src.value});fanSend({channel:id,set:{source:src.value}})};
    const cv=row.querySelector('svg.curve');if(cv){drawCurve(cv,c);curveDrag(cv,id,c)}});
}
// curve editor: x = 20..100 °C, y = 0..100 %
const CX=t=>30+(t-20)/80*300, CY=p=>150-p/100*135, IX=x=>20+(x-30)/300*80, IY=y=>(150-y)/135*100;
function curveOf(id){return (chCfg(id).curve||DEF_CURVE).map(p=>[+p[0],+p[1]])}
function drawCurve(svg,c){const pts=curveOf(c.id),live=state&&state.fanCtl?((state.fanCtl.temps||{})):{};
  const srcT={cpu:(state.cpu||{}).temp,gpu:(state.gpu||{}).temp}[chCfg(c.id).source==='gpu'||(c.kind==='gpu'&&(chCfg(c.id).source||'auto')==='auto')?'gpu':'cpu'];
  let g='';for(let x=20;x<=100;x+=20)g+=`<line x1="${CX(x)}" y1="15" x2="${CX(x)}" y2="150" stroke="rgba(255,255,255,.07)"/><text x="${CX(x)}" y="164" fill="#b4bac3" font-size="10" text-anchor="middle">${x}°</text>`;
  for(let y=0;y<=100;y+=25)g+=`<line x1="30" y1="${CY(y)}" x2="330" y2="${CY(y)}" stroke="rgba(255,255,255,.07)"/><text x="24" y="${CY(y)+3}" fill="#b4bac3" font-size="10" text-anchor="end">${y}</text>`;
  const fl=c.floor||0;g+=`<rect x="30" y="${CY(fl)}" width="300" height="${150-CY(fl)}" fill="rgba(255,77,85,.08)"/>`;
  const path=[[20,pts[0][1]],...pts,[100,pts[pts.length-1][1]]].map((p,i)=>(i?'L':'M')+CX(p[0])+' '+CY(Math.max(fl,p[1]))).join(' ');
  g+=`<path d="${path}" fill="none" stroke="var(--msi)" stroke-width="2.2"/>`;
  if(srcT!=null)g+=`<line x1="${CX(Math.min(100,Math.max(20,srcT)))}" y1="15" x2="${CX(Math.min(100,Math.max(20,srcT)))}" y2="150" stroke="var(--amd)" stroke-dasharray="3 3"/>`;
  g+=pts.map((p,i)=>`<circle data-i="${i}" cx="${CX(p[0])}" cy="${CY(p[1])}" r="6" fill="#fff" stroke="var(--msi)" stroke-width="2"/><text x="${CX(p[0])}" y="${CY(p[1])-10}" fill="#eef0f3" font-size="10" text-anchor="middle">${ltr(Math.round(p[0])+'° · '+Math.round(p[1])+'%')}</text>`).join('');
  put(svg,g)}
function curveDrag(svg,id,c){let i=-1;
  const pos=e=>{const r=svg.getBoundingClientRect();return[(e.clientX-r.left)*340/r.width,(e.clientY-r.top)*170/r.height]};
  svg.onpointerdown=e=>{const tg=e.target.closest('circle');if(!tg)return;i=+tg.dataset.i;dragging=true;svg.setPointerCapture(e.pointerId)};
  svg.onpointermove=e=>{if(i<0)return;const [x,y]=pos(e),pts=curveOf(id);
    const lo=i?pts[i-1][0]+2:20,hi=i<pts.length-1?pts[i+1][0]-2:100;
    pts[i]=[Math.round(Math.min(hi,Math.max(lo,IX(x)))),Math.round(Math.min(100,Math.max(0,IY(y))))];
    setChLocal(id,{curve:pts});drawCurve(svg,c)};
  svg.onpointerup=svg.onpointercancel=()=>{if(i<0)return;i=-1;dragging=false;fanSend({channel:id,set:{curve:curveOf(id)}})}}
$('showAll').onchange=()=>{fanKey='';state&&renderFans(state)};
$('btnElevate').onclick=()=>send({cmd:'elevate'});
function silentSet(v){const f=cfg.fans=cfg.fans||{};f.silent=Object.assign({},f.silent||{},v);fanSend({silent:v})}
$('swIdle').onclick=()=>{const on=!$('swIdle').classList.contains('on');sw('swIdle',on);silentSet({idle:on})};
$('swNight').onclick=()=>{const on=!$('swNight').classList.contains('on');sw('swNight',on);silentSet({night:on})};

$('idleMin').onchange=e=>silentSet({idleMin:+e.target.value});
$('nFrom').onchange=e=>silentSet({from:e.target.value});$('nTo').onchange=e=>silentSet({to:e.target.value});

// ---------------------------------------------------------------- gaming
let apps=null,gKey='';
function gCfg(){return Object.assign({enabled:true,overlay:true,power:true,fans:'keep',when:'always',close:[],added:[],ignored:[]},(cfg&&cfg.game)||{})}
function gSend(v){cfg.game=Object.assign((cfg&&cfg.game)||{},v);send({cmd:'game',v});gKey='';renderGame(state)}
const baseName=p=>p.split('\\').pop();
function renderGame(s){
  const g=s.game||{},c=gCfg();
  $('gIdle').classList.toggle('hidden',!!g.playing);$('gLive').classList.toggle('hidden',!g.playing);
  $('gIdleBody').textContent=g.presentmon===false?t('gNoPm'):cfg&&cfg.admin===false?t('gNoAdmin'):t('gIdleT');
  if(g.playing){
    $('gName').textContent=g.name;$('gMeta').textContent=ltr(baseName(g.path))+' · '+g.minutes+' '+t('min');
    $('gFps').textContent=g.fps??'—';$('gLow').textContent=g.low??'—';$('gMs').textContent=g.ms!=null?g.ms+' ms':'—';$('gBusy').textContent=g.gpuShare!=null?g.gpuShare+'%':'—';
    const a=g.limit&&t('gAdv')[g.limit],el=$('gAdvice');el.className='advice '+(a?g.limit:'');
    el.innerHTML=a?`<b>${a[0]}</b>${a[1]}`:esc(g.presentmon===false?t('gNoPm'):g.error?g.error:g.focused===false?t('gBack'):t('gWait'));
    const pl=[];if(g.planChanged)pl.push(t('gpPlan'));if(s.fanCtl&&s.fanCtl.gameFans)pl.push(t('gpFans')+': '+t('presets')[s.fanCtl.gameFans][0]);
    (g.closed||[]).forEach(x=>pl.push(t('gpClosed')+': '+x));
    $('gPills').innerHTML=pl.map(x=>`<span class="pill ok">${esc(x)}</span>`).join('');
  }
  const recent=(g.recent||[]).filter(r=>!c.added.includes(r.path));
  const key=[lang,JSON.stringify(c),g.playing?g.path:'',recent.map(r=>r.path).join(),apps?apps.length:-1].join('|');
  if(key===gKey)return;gKey=key;
  sw('swG',c.enabled);sw('swGO',c.overlay);sw('swGP',c.power);
  $('gWhenRow').classList.toggle('hidden',!c.overlay);
  $('gWhenSel').innerHTML=Object.entries(t('gWhens')).map(([k,v])=>`<option value="${k}" ${c.when===k?'selected':''}>${v}</option>`).join('');
  $('gFansSel').innerHTML=['keep','silent','balanced','performance','full'].map(k=>`<option value="${k}" ${c.fans===k?'selected':''}>${k==='keep'?t('keep'):t('presets')[k][0]}</option>`).join('');
  $('gApps').innerHTML=apps?apps.map(a=>`<button class="app1 ${c.close.includes(a.path)?'on':''}" data-p="${esc(a.path)}" title="${esc(a.path)}"><span>${esc(a.name)}</span><span class="dim">${a.ram?ltr(a.ram+' MB'):'—'}</span></button>`).join(''):`<span class="dim">${t('gLoad')}</span>`;
  document.querySelectorAll('.app1').forEach(b=>b.onclick=()=>{const p=b.dataset.p,l=c.close.includes(p)?c.close.filter(x=>x!==p):[...c.close,p];gSend({close:l})});
  const row=(p,name,note,act,label)=>`<div class="opt"><p><span>${esc(name)}</span><small style="unicode-bidi:plaintext">${note} · ${esc(baseName(p))}</small></p><button class="btn ghost" data-a="${act}" data-p="${esc(p)}">${label}</button></div>`;
  $('gGames').innerHTML=(g.playing?row(g.path,g.name,g.minutes+' '+t('min'),'not',t('gNot')):'')
    +c.added.filter(p=>p!==g.path).map(p=>row(p,baseName(p).replace(/\.exe$/i,''),t('gAdded'),'unadd',t('gUndo'))).join('')
    +c.ignored.map(p=>row(p,baseName(p).replace(/\.exe$/i,''),t('gIgn'),'unignore',t('gUndo'))).join('')
    +recent.filter(r=>!c.ignored.includes(r.path)).slice(0,4).map(r=>row(r.path,r.name,t('gRec'),'add',t('gAdd'))).join('');
  document.querySelectorAll('#gGames .btn').forEach(b=>b.onclick=()=>{const p=b.dataset.p,no=l=>l.filter(x=>x!==p);
    ({add:()=>gSend({added:[...no(c.added),p],ignored:no(c.ignored)}),not:()=>gSend({added:no(c.added),ignored:[...no(c.ignored),p]}),unadd:()=>gSend({added:no(c.added)}),unignore:()=>gSend({ignored:no(c.ignored)})})[b.dataset.a]()});
}
$('swG').onclick=()=>gSend({enabled:!gCfg().enabled});$('swGO').onclick=()=>gSend({overlay:!gCfg().overlay});$('swGP').onclick=()=>gSend({power:!gCfg().power});
$('gWhenSel').onchange=e=>gSend({when:e.target.value});
$('gFansSel').onchange=e=>gSend({fans:e.target.value});

// settings
function sw(id,on){$(id).classList.toggle('on',!!on)}
function ov(v){send({cmd:'overlay',v})}
function renderSettings(){
  if(!cfg)return;const o=cfg.overlay;
  sw('swStartup',cfg.startup);sw('swOv',o.enabled&&!o.off);sw('swLock',o.lock);
  $('ovPos').innerHTML=Object.entries(t('pos')).filter(([k])=>k!=='custom'||o.pos==='custom').map(([k,v])=>`<option value="${k}" ${o.pos===k?'selected':''}>${v}</option>`).join('');
  $('ovLayout').innerHTML=Object.entries(t('layout')).map(([k,v])=>`<option value="${k}" ${o.layout===k?'selected':''}>${v}</option>`).join('');
  $('ovOp').value=o.opacity;$('ovOpV').textContent=o.opacity+'%';$('ovSc').value=o.scale;$('ovScV').textContent=o.scale+'%';
  const items=o.items||[];
  $('ovItems').innerHTML=Object.entries(t('items')).map(([k,v])=>`<button class="chip ${items.includes(k)?'on':''}" data-k="${k}">${v}</button>`).join('');
  document.querySelectorAll('#ovItems .chip').forEach(b=>b.onclick=()=>{const k=b.dataset.k,cur=(cfg.overlay.items||[]).slice();
    const i=cur.indexOf(k);if(i>=0)cur.splice(i,1);else{const order=Object.keys(T.en.items);cur.push(k);cur.sort((a,b)=>order.indexOf(a)-order.indexOf(b))}
    cfg.overlay.items=cur;renderSettings();ov({items:cur})});
  $('ver').textContent='v'+cfg.version}
$('swStartup').onclick=()=>{cfg.startup=!cfg.startup;sw('swStartup',cfg.startup);send({cmd:'startup',v:cfg.startup})};
$('swOv').onclick=()=>{cfg.overlay.enabled=!(cfg.overlay.enabled&&!cfg.overlay.off);cfg.overlay.off=!cfg.overlay.enabled;sw('swOv',cfg.overlay.enabled);ov({enabled:cfg.overlay.enabled})};
$('swLock').onclick=()=>{cfg.overlay.lock=!cfg.overlay.lock;sw('swLock',cfg.overlay.lock);ov({lock:cfg.overlay.lock})};
$('ovPos').onchange=e=>ov({pos:e.target.value});
$('ovLayout').onchange=e=>ov({layout:e.target.value});
$('ovOp').oninput=e=>{$('ovOpV').textContent=e.target.value+'%'};$('ovOp').onchange=e=>ov({opacity:+e.target.value});
$('ovSc').oninput=e=>{$('ovScV').textContent=e.target.value+'%'};$('ovSc').onchange=e=>ov({scale:+e.target.value});

