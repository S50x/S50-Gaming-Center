// S50 Gaming Center - power, storage and sessions pages, dust detector, alerts and updates.
// Loaded after the script in index.html and shares its helpers ($, t, send, esc, ltr, sw, state, cfg, page, lang).
const HT={
 en:{live:'Right now',total:'Together',totalD:'CPU + graphics card. The rest of the PC and the monitor aren’t measured.',last5:'Last 5 minutes',energy:'Energy used',today:'Today',week:'7 days',month:'30 days',hoursOn:'h on',
  price:'Electricity price per kWh',priceD:'Enter it to see the cost, in your own currency.',cost:'cost',days14:'Last 14 days',inGames:'in games',noEnergy:'The first day is being recorded now.',
  plan:'Windows power plan',planD:'Click one to switch.',cpuS:'CPU',gpuS:'Graphics card',
  drvReading:'Reading the drives…',dTemp:'Temperature',dLife:'Life left',dHours:'Hours on',dWritten:'Written',dRead:'Read',dWrite:'Write',free:'free',noData:'not reported',
  dh:['Healthy','Needs attention','Failing'],dhU:'Health unknown',gamesT:'Biggest games',gamesD:'Steam and Epic libraries, by size on disk.',noGames:'No Steam or Epic games found.',never:'not played',played:'last played',libQ:'Search your games',libRe:'Refresh',libLoad:'Looking for your games…',libNo:'No games found. Open a game once, or add it from the Gaming page.',libNoQ:'No game with this name.',libPlay:'▶ Play',libGo:'Starting…',libBad:'Could not start it. Press Refresh and try again.',libPc:'On this PC',libNot:'not installed',libGet:'Install',loT:'Left behind by removed games',loD:'Nothing is chosen for you. What you choose goes to the Recycle Bin.',loNo:'Nothing found.',loLoad:'Looking…',loSave:'May hold your saves',loGo:'Move to Recycle Bin',loSure:'Sure?',loSureS:'Saves too. Sure?',loOk:'Moved to the Recycle Bin.',loBad:'Some could not be moved. Close the game and its store, then try again.',loErr:'Could not read the game folders.',un:'Uninstall',unS:'Steam asks you first, then removes the game.',unE:'Opens your Epic library: press the three dots on the game, then Uninstall.',unT:'Uninstall other programs',unD:'Opens the Windows list of installed programs.',unB:'Open programs',cleanT:'Need space?',cleanD:'Opens the Windows clean-up page. S50 never deletes files by itself.',cleanB:'Open clean-up',
  sEmpty:'No sessions yet',sEmptyD:'Play any game for 2 minutes or more and its report appears here when you close it.',sWeek:'This week',sCount:'Sessions',sMost:'Most played',sHist:'Sessions',cGame:'Game',cWhen:'When',cTime:'Length',cHot:'GPU max',
  sBack:'All sessions',sDel:'Delete',sDelQ:'Delete for good?',avgFps:'Average FPS',low1:'1 % low',length:'Length',energyU:'Energy',maxT:'max',avgT:'avg',vsLast:'vs last time',sameLast:'same as last time',firstTime:'First recorded session of this game',limitT:'What limited the FPS',limN:{gpu:'Graphics card',cpu:'CPU / engine',cap:'FPS limit'},fpsOver:'FPS during the session',tempOver:'Temperatures during the session',noFps:'No FPS was recorded',loads:'Load',watts:'Power',mem:'Memory',minU:'min',hU:'h',
  dustT:'Dust detector',dustD:'Compares how well the coolers work now with your first days, at the same load and allowing for the room’s temperature.',
  dst:{learning:'Learning',ok:'Clean',watch:'Slightly weaker',dusty:'Needs cleaning'},dLearn:(n,m)=>`${n} of ${m} days of steady gaming measured`,dDeg:v=>v>0?`${v}° hotter than your first days`:`No hotter than your first days`,dLast:(T,W)=>`Last measured ${T}° at ${W} W`,cleanedB:'I cleaned it',cleanedD:'Starts a new comparison from today.',cleanedOn:'Last cleaned',cleanedQ:'Start over?',
  alT:'Alerts',alOn:'Alerts',alOnD:'A small S50 window in the corner. Ordinary ones wait until you finish playing.',alCpu:'CPU too hot at',alGpu:'Graphics card too hot at',alSnd:'Sound for urgent alerts',alSndD:'Heat, or a CPU fan or pump that stopped.',alRep:'Report after each game',alRepD:'Length, FPS and highest temperature.',alDrv:'Drives',alDrvD:'Almost full, hot or failing.',alDust:'Dust',alDustD:'When cooling gets clearly weaker.',
  upT:'Updates',upDrv:'NVIDIA driver',upChk:'Check once a day',upChkD:'Asks NVIDIA’s site for the newest Game Ready driver. Nothing about you is sent.',upNow:'Check now',upOpen:'Open download page',upNew:(a,b)=>`${b} is out. You have ${a}.`,upOk:a=>`${a} is the newest.`,upWait:'Not checked yet',upErr:'Couldn’t reach NVIDIA. Try again later.',
  recent:'Alerts',hide:'Hide',al:{cpuHot:'CPU was too hot',gpuHot:'Graphics card was too hot',fan:'Fan stopped',driveBad:'Drive needs attention',driveHot:'Drive was hot',driveFull:'Drive almost full',dust:'Cooling got weaker',driver:'New NVIDIA driver',app:'S50 update'},
  apInstall:'Update now',apOpen:'Open download page',apDown:p=>`Downloading… ${p}%`,apInst:'Installing… S50 will close and open again',apGame:'Finish your game first. S50 restarts to update.',apBusy:'GitHub is busy. S50 tries again in an hour',apSum:'the file did not match its checksum, so it was not run',apWait:'a new version is out but not approved by its maker yet. S50 looks again in an hour',apBad:'the new version has a wrong signature, so S50 will not install it. Do not install it yourself either',apAuto:'Check for S50 updates once a day',apAutoD:'Looks at the project’s page on GitHub. Nothing installs until you press Update now.',apSt:{off:'No update source set',idle:'Not checked yet',none:'No version has been published on GitHub yet',error:'Update problem'},apNet:'could not reach GitHub. Check your internet connection',apOk:v=>`You have the newest version, ${v}`,apNew:(a,b)=>`Version ${b} is out. You have ${a}.`},
 ar:{live:'الحين',total:'المجموع',totalD:'المعالج مع كرت الشاشة. باقي الجهاز والشاشة ما ينقاسون.',last5:'آخر 5 دقايق',energy:'استهلاك الكهرباء',today:'اليوم',week:'7 أيام',month:'30 يوم',hoursOn:'ساعة تشغيل',
  price:'سعر الكيلوواط ساعة',priceD:'اكتبه عشان تشوف التكلفة، بعملتك.',cost:'التكلفة',days14:'آخر 14 يوم',inGames:'في الألعاب',noEnergy:'أول يوم ينحسب الحين.',
  plan:'خطة الطاقة في ويندوز',planD:'اضغط على وحدة عشان تحوّل لها.',cpuS:'المعالج',gpuS:'كرت الشاشة',
  drvReading:'أقرأ الهاردات…',dTemp:'الحرارة',dLife:'العمر الباقي',dHours:'ساعات التشغيل',dWritten:'انكتب عليه',dRead:'قراءة',dWrite:'كتابة',free:'فاضي',noData:'ما يعطي قراءة',
  dh:['سليم','يحتاج انتباه','فيه عطل'],dhU:'الحالة مو معروفة',gamesT:'أكبر الألعاب',gamesD:'من مكتبة Steam و Epic، حسب حجمها.',noGames:'ما لقيت ألعاب Steam أو Epic.',never:'ما انلعبت',played:'آخر لعب',libQ:'ابحث في ألعابك',libRe:'تحديث القائمة',libLoad:'أدوّر على ألعابك...',libNo:'ما لقيت ألعاب. افتح اللعبة مرة، أو أضفها من صفحة القيمنق.',libNoQ:'ما فيه لعبة بهالاسم.',libPlay:'▶ تشغيل',libGo:'يفتح...',libBad:'ما قدرت أشغلها. اضغط تحديث القائمة وجرّب من جديد.',libPc:'على الجهاز',libNot:'مو مثبتة',libGet:'تثبيت',loT:'بقايا الألعاب المحذوفة',loD:'ما ينختار شي لحاله، واللي تختاره يروح لسلة المحذوفات.',loNo:'ما فيه بقايا.',loLoad:'أدوّر...',loSave:'ممكن فيه تخزيناتك',loGo:'نقل لسلة المحذوفات',loSure:'متأكد؟',loSureS:'معها تخزينات، متأكد؟',loOk:'انتقلت لسلة المحذوفات.',loBad:'بعضها ما انتقل. اقفل اللعبة والمتجر وجرّب من جديد.',loErr:'ما قدرت أقرأ مجلدات الألعاب.',un:'إلغاء التثبيت',unS:'Steam يسألك أول، وبعدها يحذف اللعبة.',unE:'يفتح مكتبة Epic: اضغط النقاط الثلاث عند اللعبة، ثم Uninstall.',unT:'إلغاء تثبيت باقي البرامج',unD:'يفتح قائمة البرامج المثبتة في ويندوز.',unB:'فتح البرامج',cleanT:'تحتاج مساحة؟',cleanD:'يفتح صفحة التنظيف في ويندوز. S50 ما يحذف ملفات من نفسه.',cleanB:'فتح التنظيف',
  sEmpty:'ما فيه جلسات للحين',sEmptyD:'العب أي لعبة دقيقتين أو أكثر، ويطلع تقريرها هنا لما تقفلها.',sWeek:'هالأسبوع',sCount:'الجلسات',sMost:'أكثر لعبة',sHist:'الجلسات',cGame:'اللعبة',cWhen:'متى',cTime:'المدة',cHot:'أعلى حرارة GPU',
  sBack:'كل الجلسات',sDel:'حذف',sDelQ:'تحذفها نهائيًا؟',avgFps:'متوسط FPS',low1:'أقل 1٪',length:'المدة',energyU:'الكهرباء',maxT:'أعلى',avgT:'متوسط',vsLast:'عن آخر مرة',sameLast:'نفس آخر مرة',firstTime:'أول جلسة مسجلة لهاللعبة',limitT:'وش كان ماسك الـ FPS',limN:{gpu:'كرت الشاشة',cpu:'المعالج / المحرك',cap:'حد FPS'},fpsOver:'الـ FPS خلال الجلسة',tempOver:'الحرارة خلال الجلسة',noFps:'ما انسجل FPS',loads:'الضغط',watts:'الواط',mem:'الذاكرة',minU:'د',hU:'س',
  dustT:'كاشف الغبار',dustD:'يقارن قوة التبريد الحين بأول أيامك، بنفس الضغط، ويحسب حساب حرارة الغرفة.',
  dst:{learning:'يتعلم',ok:'نظيف',watch:'أضعف شوي',dusty:'يحتاج تنظيف'},dLearn:(n,m)=>`انقاس ${n} من ${m} أيام لعب ثابت`,dDeg:v=>v>0?`أحر بـ ${ltr(v+'°')} من أول أيامك`:`مو أحر من أول أيامك`,dLast:(T,W)=>`آخر قياس ${ltr(T+'°')} على ${ltr(W+' W')}`,cleanedB:'نظّفته',cleanedD:'تبدأ المقارنة من جديد من اليوم.',cleanedOn:'آخر تنظيف',cleanedQ:'نبدأ من جديد؟',
  alT:'التنبيهات',alOn:'التنبيهات',alOnD:'نافذة صغيرة من S50 بالزاوية. العادية تنتظر لين تخلص لعبك.',alCpu:'المعالج حار عند',alGpu:'كرت الشاشة حار عند',alSnd:'صوت للتنبيهات العاجلة',alSndD:'الحرارة، أو مروحة المعالج أو المضخة لو وقفت.',alRep:'تقرير بعد كل لعبة',alRepD:'المدة والـ FPS وأعلى حرارة.',alDrv:'الهاردات',alDrvD:'قربت تمتلي أو حارة أو فيها عطل.',alDust:'الغبار',alDustD:'لما يضعف التبريد بشكل واضح.',
  upT:'التحديثات',upDrv:'تعريف NVIDIA',upChk:'فحص مرة باليوم',upChkD:'يسأل موقع NVIDIA عن أحدث تعريف Game Ready. ما ينرسل شي عنك.',upNow:'افحص الحين',upOpen:'فتح صفحة التحميل',upNew:(a,b)=>`نزل ${ltr(b)}، وعندك ${ltr(a)}.`,upOk:a=>`${ltr(a)} هو الأحدث.`,upWait:'ما انفحص للحين',upErr:'ما قدرت أوصل لـ NVIDIA. جرّب بعدين.',
  recent:'التنبيهات',hide:'إخفاء',al:{cpuHot:'المعالج كان حار',gpuHot:'كرت الشاشة كان حار',fan:'مروحة وقفت',driveBad:'هارد يحتاج انتباه',driveHot:'هارد كان حار',driveFull:'المساحة قربت تخلص',dust:'التبريد صار أضعف',driver:'تعريف NVIDIA جديد',app:'تحديث لـ S50'},
  apInstall:'تحديث الحين',apOpen:'فتح صفحة التحميل',apDown:p=>`جاري التحميل… ${ltr(p+'%')}`,apInst:'جاري التثبيت… S50 يقفل ويفتح لحاله',apGame:'خلّص لعبتك أول. S50 يعيد تشغيل نفسه عشان يتحدّث.',apBusy:'GitHub مشغول الحين، وS50 يجرب مرة ثانية بعد ساعة',apSum:'الملف ما طابق بصمته، فما اشتغل',apWait:'فيه نسخة جديدة بس صاحب البرنامج ما اعتمدها للحين. S50 يشيّك بعد ساعة',apBad:'النسخة الجديدة توقيعها غلط، فما راح يثبتها S50. لا تثبتها بنفسك',apAuto:'فحص تحديثات S50 مرة باليوم',apAutoD:'يشوف صفحة المشروع على GitHub. ما يتثبت شي إلا لما تضغط تحديث الحين.',apSt:{off:'مصدر التحديث مو محدد',idle:'ما انفحص للحين',none:'ما نزلت أي نسخة على GitHub للحين',error:'مشكلة في التحديث'},apNet:'ما قدرت أوصل لـ GitHub. شيّك على النت',apOk:v=>`عندك أحدث نسخة، ${ltr(v)}`,apNew:(a,b)=>`نزلت نسخة ${ltr(b)}، وعندك ${ltr(a)}.`}};
Object.keys(HT).forEach(l=>Object.assign(T[l],HT[l]));

const C_CPU='#d43d0a',C_GPU='#6fae00',C_ONE='#d8dde5';       // checked for colour-blind readers on the dark surface
const num=(v,d=0)=>v==null?'—':Number(v).toLocaleString('en-US',{maximumFractionDigits:d});
const loc=()=>lang==='ar'?'ar-SA-u-ca-gregory-nu-latn':'en-GB';
const when=s=>new Date(s).toLocaleString(loc(),{weekday:'short',day:'numeric',month:'short',hour:'numeric',minute:'2-digit'});
const day=s=>new Date(s).toLocaleDateString(loc(),{day:'numeric',month:'short'});
const localDay=d=>d.getFullYear()+'-'+String(d.getMonth()+1).padStart(2,'0')+'-'+String(d.getDate()).padStart(2,'0');
function dur(secs){const m=Math.round(secs/60),h=Math.floor(m/60);return h?ltr(h)+' '+t('hU')+(m%60?' '+ltr(m%60)+' '+t('minU'):''):ltr(m)+' '+t('minU')}
const tile=(label,value,note)=>`<div><span class="dim">${label}</span><b>${value}</b>${note?`<small class="dim">${note}</small>`:''}</div>`;

// ---------------------------------------------------------------- charts
let tip=null;
function showTip(e,html){if(!tip){tip=document.createElement('div');tip.className='tip';document.body.append(tip)}
  tip.innerHTML=html;tip.style.display='block';const w=tip.offsetWidth,x=e.clientX+14+w>innerWidth?e.clientX-w-14:e.clientX+14;tip.style.left=Math.max(4,x)+'px';tip.style.top=Math.max(4,e.clientY-tip.offsetHeight-10)+'px'}
function hideTip(){if(tip)tip.style.display='none'}
function niceMax(v){const p=Math.pow(10,Math.floor(Math.log10(Math.max(1,v))));for(const k of[1,1.5,2,2.5,3,4,5,6,8,10])if(v<=k*p)return k*p;return 10*p}
const legend=ss=>ss.length<2?'':`<div class="legend">${ss.map(s=>`<span><i style="background:${s.color}"></i>${s.name}</span>`).join('')}</div>`;
// series: [{name,color,vals}], o: {unit, x:i=>label, h, min}. Time always runs left to right.
function lineChart(el,series,o){
  const W=Math.max(320,el.clientWidth||700),H=o.h||150,L=36,R=10,TP=8,B=20,n=Math.max(...series.map(s=>s.vals.length));
  if(n<2){el.innerHTML='';return}
  const all=series.flatMap(s=>s.vals).filter(v=>v!=null),min=o.min||0,max=Math.max(min+1,niceMax(Math.max(...all,1)));
  const X=i=>L+(W-L-R)*i/(n-1),Y=v=>TP+(H-TP-B)*(1-(Math.max(min,v)-min)/(max-min));
  let g='';for(let k=0;k<=2;k++){const v=min+(max-min)*k/2;g+=`<line x1="${L}" x2="${W-R}" y1="${Y(v)}" y2="${Y(v)}" stroke="rgba(255,255,255,.07)"/><text x="${L-6}" y="${Y(v)+3}" text-anchor="end">${num(v)}</text>`}
  [0,.5,1].forEach(f=>{const i=Math.round((n-1)*f);g+=`<text x="${X(i)}" y="${H-5}" text-anchor="${f===0?'start':f===1?'end':'middle'}">${o.x(i)}</text>`});
  series.forEach(s=>{let d='',pen=false;s.vals.forEach((v,i)=>{if(v==null){pen=false;return}d+=(pen?'L':'M')+X(i).toFixed(1)+' '+Y(v).toFixed(1);pen=true});g+=`<path d="${d}" fill="none" stroke="${s.color}" stroke-width="2" stroke-linejoin="round"/>`});
  el.innerHTML=legend(series)+`<svg class="chart" viewBox="0 0 ${W} ${H}" width="100%" height="${H}" direction="ltr">${g}<line class="cross" y1="${TP}" y2="${H-B}" stroke="rgba(255,255,255,.45)" visibility="hidden"/></svg>`;
  const svg=el.querySelector('svg'),cr=svg.querySelector('.cross');
  svg.onpointermove=e=>{const r=svg.getBoundingClientRect(),i=Math.max(0,Math.min(n-1,Math.round(((e.clientX-r.left)*W/r.width-L)/(W-L-R)*(n-1))));
    cr.setAttribute('x1',X(i));cr.setAttribute('x2',X(i));cr.setAttribute('visibility','visible');
    showTip(e,`<span class="dim">${o.x(i)}</span>`+series.map(s=>`<div><i style="background:${s.color}"></i>${s.name} <b>${s.vals[i]==null?'—':ltr(num(s.vals[i])+(o.unit||''))}</b></div>`).join(''))};
  svg.onpointerleave=()=>{cr.setAttribute('visibility','hidden');hideTip()};
}
function barChart(el,rows,o){                                 // rows: [{label,v,tip}]
  const max=Math.max(...rows.map(r=>r.v),.001);
  el.innerHTML=`<div class="cols" dir="ltr">${rows.map((r,i)=>`<div class="col" data-i="${i}"><span class="val">${r.v&&(r.v===max||i===rows.length-1)?o.fmt(r.v):''}</span><i style="height:${r.v?Math.max(2,r.v/max*100):0}px"></i><span class="lab">${r.label}</span></div>`).join('')}</div>`;
  el.querySelectorAll('.col').forEach(c=>{c.onpointermove=e=>showTip(e,rows[c.dataset.i].tip);c.onpointerleave=hideTip});
}

// ---------------------------------------------------------------- power
let power=null,liveW=[],lastBars='';
function openPower(){send({cmd:'power'});lastBars='';if(state)renderPower(state)}
function renderPower(s,tick){
  const c=s.cpu||{},g=s.gpu||{};
  put($('pwTiles'),tile(t('total'),ltr(num((c.power||0)+(g.power||0))+' W'))+tile(t('cpuS'),c.power!=null?ltr(c.power+' W'):'—')+tile(t('gpuS'),g.power!=null?ltr(g.power+' / '+(g.powerLimit||'—')+' W'):'—'));
  if(!power)return;
  if(tick){liveW.push([c.power||0,g.power||0]);if(liveW.length>300)liveW.shift()}
  if(!$('pwChart').matches(':hover'))lineChart($('pwChart'),[{name:t('cpuS'),color:C_CPU,vals:liveW.map(x=>x[0])},{name:t('gpuS'),color:C_GPU,vals:liveW.map(x=>x[1])}],{unit:' W',h:150,x:i=>{const a=liveW.length-1-i;return '-'+Math.floor(a/60)+':'+String(a%60).padStart(2,'0')}});
  const key=lang+JSON.stringify(power.days)+JSON.stringify(power.plans)+(cfg&&cfg.price);if(key===lastBars)return;lastBars=key;
  const price=+(cfg&&cfg.price)||0,by=Object.fromEntries(power.days.map(d=>[d.d,d]));
  const back=n=>{const a=[];for(let i=n-1;i>=0;i--){const d=new Date();d.setDate(d.getDate()-i);const k=localDay(d);a.push(by[k]||{d:k,wh:0,secs:0,game:0})}return a};
  const sum=n=>{const a=back(n),wh=a.reduce((x,d)=>x+d.wh,0),h=a.reduce((x,d)=>x+d.secs,0)/3600;return tile(t(n===1?'today':n===7?'week':'month'),ltr(num(wh/1000,2)+' kWh'),(price?t('cost')+' '+ltr(num(wh/1000*price,2))+' · ':'')+ltr(num(h,1))+' '+t('hoursOn'))};
  $('pwSums').innerHTML=sum(1)+sum(7)+sum(30);
  barChart($('pwBars'),back(14).map(d=>({label:new Date(d.d+'T12:00').getDate(),v:d.wh/1000,tip:`<span class="dim">${day(d.d+'T12:00')}</span><div><b>${ltr(num(d.wh/1000,2)+' kWh')}</b></div><div>${ltr(num(d.game/1000,2)+' kWh')} ${t('inGames')}</div>${price?`<div>${t('cost')} ${ltr(num(d.wh/1000*price,2))}</div>`:''}`})),{fmt:v=>num(v,2)});
  if(document.activeElement!==$('pwPrice'))$('pwPrice').value=price||'';
  const ar={'381b4222-f694-41f0-9685-ff5bb260df2e':'متوازن','a1841308-3541-4fab-bc81-f71556f20b4a':'توفير الطاقة','8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c':'أداء عالي'};
  $('pwPlans').innerHTML=power.plans.map(p=>`<button class="preset ${p.on?'on':''}" data-id="${esc(p.id)}"><b>${esc(lang==='ar'&&ar[p.id]||p.name)}</b></button>`).join('');
  $('pwPlans').querySelectorAll('button').forEach(b=>b.onclick=()=>send({cmd:'plan',v:b.dataset.id}));
}
$('pwPrice').onchange=e=>{const v=Math.max(0,parseFloat(e.target.value)||0);cfg.price=v;send({cmd:'price',v});lastBars='';state&&renderPower(state)};

// ---------------------------------------------------------------- storage
let games=null,gamesKey='';
function openStorage(){send({cmd:'games'});if(!loBusy)send({cmd:'leftovers'});renderLeft();gamesKey='';if(state)renderStorage(state)}
function renderStorage(s){
  const list=s.drives,io=Object.fromEntries((s.io||[]).map(x=>[x.n,x]));
  put($('drives'),!list?`<div class="card dim">${t('drvReading')}</div>`:list.map(d=>{
    const bad=d.health===1||d.health===2||(d.life!=null&&d.life<=10),q=io[d.n]||{},r=rate(q.r||0),w=rate(q.w||0),na=`<span class="dim" style="font-size:12px">${t('noData')}</span>`;
    return `<div class="card"><h2>${esc(d.name)}<small>${ltr([d.bus,d.kind,d.size>=1000?num(d.size/1000,1)+' TB':d.size+' GB'].filter(Boolean).join(' · '))}</small><span class="pill ${bad?'bad':d.health===0?'ok':''}" style="margin-inline-start:auto">${d.health===0&&bad?t('dh')[1]:t('dh')[d.health]||t('dhU')}</span></h2>
     <div class="tiles">${tile(t('dTemp'),d.temp!=null?`<span style="color:${d.temp>=70?'var(--bad)':d.temp>=60?'var(--warn)':''}">${ltr(num(d.temp)+'°')}</span>`:na)}${tile(t('dLife'),d.life!=null?ltr(num(d.life)+'%'):na)}${tile(t('dHours'),d.hours!=null?num(d.hours):na)}${tile(t('dWritten'),d.written!=null?ltr(num(d.written,1)+' TB'):na)}${tile(t('dRead'),ltr(r.join(' ')))}${tile(t('dWrite'),ltr(w.join(' ')))}</div>
     ${(d.vols||[]).map(v=>{const u=v.total-v.free,low=v.free<15||v.free<v.total*.05;return `<div class="disk"><span class="l">${v.l}</span><div class="dbar"><i style="width:${v.total?u/v.total*100:0}%;${low?'background:rgba(255,77,85,.75)':''}"></i><span>${ltr(gb(u)+' / '+gb(v.total))}</span><em>${ltr(gb(v.free))} ${t('free')}</em></div></div>`}).join('')}</div>`}).join(''));
  const key=lang+JSON.stringify(games);if(key===gamesKey)return;gamesKey=key;
  if(!games)return;
  const top=games.length?games[0].gb:1;
  $('gamesList').innerHTML=games.length?games.slice(0,20).map(g=>`<div class="gsz"><span class="nm">${esc(g.name)}<small class="dim">${esc(g.store)} · ${esc(g.drive)}${g.store==='Steam'?' · '+(g.played>86400?t('played')+' '+new Date(g.played*1000).toLocaleDateString(loc(),{day:'numeric',month:'short',year:'numeric'}):t('never')):''}</small></span><div class="bar"><i style="width:${g.gb/top*100}%;background:var(--msi)"></i></div><b>${ltr(num(g.gb,1)+' GB')}</b><button class="btn ghost" data-s="${esc(g.store)}" data-id="${esc(g.id)}" title="${esc(t(g.store==='Steam'?'unS':'unE'))}">${t('un')}</button></div>`).join(''):`<div class="dim">${t('noGames')}</div>`;
}
$('gamesList').onclick=e=>{const b=e.target.closest('[data-s]');if(b)send({cmd:'uninstall',v:{store:b.dataset.s,id:b.dataset.id}})};
$('btnApps').onclick=()=>send({cmd:'uninstall',v:{store:'Windows'}});
window.addEventListener('focus',()=>{if(page==='storage'){send({cmd:'games'});if(!loBusy&&!loSel.size)send({cmd:'leftovers'})}});   // back from uninstalling
// what removed games left behind: choose, press twice, Recycle Bin
var left=null,loSel=new Set(),loBusy=false,loArm=0;      // var: openStorage may run first
function loBtn(){const b=$('loGo'),l=(left||[]).filter(x=>loSel.has(x.key)),mb=l.reduce((a,x)=>a+x.mb,0);
  b.disabled=loBusy||!l.length;b.textContent=loArm?t(l.some(x=>x.saves)?'loSureS':'loSure'):t('loGo')+(l.length?' ('+size(mb)+')':'')}
const size=mb=>ltr(mb>=1024?num(mb/1024,1)+' GB':num(mb,mb<10?1:0)+' MB').replace(/<[^>]*>/g,'');
function renderLeft(){
  put($('loList'),!left?`<div class="dim">${t('loLoad')}</div>`:!left.length?`<div class="dim">${t('loNo')}</div>`:left.map(x=>`<label class="lo"><input type="checkbox" data-k="${esc(x.key)}"><span><span dir="auto">${esc(x.game)}</span><small title="${esc(x.path)}"><bdi>${esc(x.path)}</bdi></small></span>${x.saves?`<em>${t('loSave')}</em>`:'<i></i>'}<b>${size(x.mb)}</b></label>`).join(''));
  $('loList').querySelectorAll('input').forEach(i=>i.checked=loSel.has(i.dataset.k));loBtn()}
function loOff(){clearTimeout(loArm);loArm=0}
$('loList').onchange=e=>{const k=e.target.dataset.k;if(!k)return;loOff();e.target.checked?loSel.add(k):loSel.delete(k);loBtn()};
$('loGo').onclick=()=>{if(loArm){loOff();loBusy=true;send({cmd:'clean',v:[...loSel]});loBtn();return}
  loArm=setTimeout(()=>{loArm=0;loBtn()},4000);$('loMsg').textContent='';loBtn()};
function leftovers(m){
  if(loBusy&&m.done==null&&!m.failed)return;                            // an older answer
  if(m.done==null&&loSel.size)return;                                   // do not change the list under a choice
  if(m.done!=null)$('loMsg').textContent=t(m.done===m.asked?'loOk':'loBad');else if(m.failed)$('loMsg').textContent=t('loErr');
  loBusy=false;loOff();loSel.clear();left=m.items;renderLeft();if(m.done)send({cmd:'games'})}
$('btnClean').onclick=()=>send({cmd:'cleanup'});

// ---------------------------------------------------------------- my games: press one to start it
let lib=null,covers={},busy='';const icons=new Set();
function openLibrary(){send({cmd:'library'});renderLibrary()}
function renderLibrary(){
  $('libQ').placeholder=t('libQ');
  const q=$('libQ').value.trim().toLowerCase(),l=(lib||[]).filter(g=>g.name.toLowerCase().includes(q));
  $('libNone').textContent=!lib?t('libLoad'):!lib.length?t('libNo'):!l.length?t('libNoQ'):'';
  put($('libGrid'),l.map(g=>{let h=0;for(const c of g.name)h=(h*31+c.codePointAt(0))%360;
    return `<button class="game ${busy===g.key?'busy':''} ${g.here===false?'off':''}" data-key="${esc(g.key)}" title="${esc(g.name)}"><div class="art ${icons.has(g.key)?'hasIco':''}" style="background:hsl(${h} 40% 26%)"><span>${esc([...g.name][0].toUpperCase())}</span>${covers[g.key]?`<img alt="" class="${icons.has(g.key)?'ico':''}" src="${esc(covers[g.key])}">`:''}<em>${t(busy===g.key?'libGo':g.here===false?'libGet':'libPlay')}</em></div><p><span dir="auto">${esc(g.name)}</span><small>${esc(g.store||t('libPc'))}${g.here===false?' · '+t('libNot'):''}</small></p></button>`}).join(''));
}
$('libQ').oninput=renderLibrary;
$('libRe').onclick=()=>{lib=null;openLibrary()};
$('libGrid').onclick=e=>{const b=e.target.closest('[data-key]');if(!b||busy)return;   // one press, one game
  busy=b.dataset.key;$('libMsg').textContent='';send({cmd:'play',v:busy});renderLibrary();setTimeout(()=>{busy='';renderLibrary()},5000)};
// one picture at a time, without drawing the whole page again
function addCover(m){const had=covers[m.key];covers[m.key]=m.src;if(m.icon)icons.add(m.key);if(had)return;
  const b=[...document.querySelectorAll('.game')].find(x=>x.dataset.key===m.key);if(!b)return;
  const i=new Image();i.alt='';i.src=m.src;if(m.icon){i.className='ico';b.querySelector('.art').classList.add('hasIco')}b.querySelector('.art span').after(i)}
function played(m){if(!m.ok){busy='';$('libMsg').textContent=t('libBad');renderLibrary()}}

// ---------------------------------------------------------------- sessions
let sess=null,cur=null;
function openSessions(){cur=null;send({cmd:'sessions'});renderSessions()}
function renderSessions(){
  $('sDetail').classList.toggle('hidden',!cur);$('sAll').classList.toggle('hidden',!!cur);
  if(cur){renderSession(cur);return}
  if(!sess)return;
  $('sNone').classList.toggle('hidden',sess.length>0);$('sHave').classList.toggle('hidden',!sess.length);
  if(!sess.length)return;
  const wk=sess.filter(s=>Date.now()-new Date(s.start)<7*864e5),by={};sess.forEach(s=>by[s.name]=(by[s.name]||0)+s.secs);
  const top=Object.entries(by).sort((a,b)=>b[1]-a[1])[0];
  $('sTiles').innerHTML=tile(t('sWeek'),dur(wk.reduce((a,s)=>a+s.secs,0)))+tile(t('sCount'),num(sess.length))+tile(t('sMost'),`<span dir="auto" style="font-size:16px">${esc(top[0])}</span>`,dur(top[1]));
  $('sRows').innerHTML=sess.map(s=>`<tr tabindex="0" data-id="${esc(s.id)}"><td><span dir="auto">${esc(s.name)}</span></td><td>${when(s.start)}</td><td>${dur(s.secs)}</td><td class="n">${esc(s.fps??'—')}</td><td class="n">${esc(s.low??'—')}</td><td class="n">${s.gpuT?esc(s.gpuT.max)+'°':'—'}</td></tr>`).join('');
  $('sRows').querySelectorAll('tr').forEach(r=>{r.onclick=()=>send({cmd:'session',v:r.dataset.id});r.onkeydown=e=>{if(e.key==='Enter')r.onclick()}});
}
function renderSession(s){
  const prev=(sess||[]).find(x=>x.name===s.name&&x.start<s.start),pair=(o,u)=>o?ltr(esc(o.avg+u))+` <small class="dim">${t('maxT')} ${ltr(esc(o.max+u))}</small>`:'—';
  const diff=(a,b,less,u='')=>{if(!prev||a==null||b==null)return '';const d=a-b;if(!d)return t('sameLast');const good=less?d<0:d>0;return `<span style="color:${good?'var(--good)':'var(--warn)'}">${ltr((d>0?'+':'−')+Math.abs(d)+u)}</span> ${t('vsLast')}`};
  $('sName').textContent=s.name;$('sWhen').textContent=when(s.start);
  $('sFirst').textContent=prev?'':t('firstTime');
  $('sStats').innerHTML=tile(t('avgFps'),esc(s.fps??'—'),s.fps==null?t('noFps'):diff(s.fps,prev&&prev.fps))+tile(t('low1'),esc(s.low??'—'),diff(s.low,prev&&prev.low))+tile(t('length'),dur(s.secs))
    +tile(t('cpuS')+' · '+t('temp'),pair(s.cpuT,'°'),diff(s.cpuT&&s.cpuT.avg,prev&&prev.cpuT&&prev.cpuT.avg,1,'°'))+tile(t('gpuS')+' · '+t('temp'),pair(s.gpuT,'°'),diff(s.gpuT&&s.gpuT.avg,prev&&prev.gpuT&&prev.gpuT.avg,1,'°'))+tile(t('energyU'),ltr(num(s.wh/1000,2)+' kWh'))
    +tile(t('cpuS')+' · '+t('loads'),pair(s.cpuL,'%'))+tile(t('gpuS')+' · '+t('loads'),pair(s.gpuL,'%'))+tile(t('gpuS')+' · '+t('watts'),pair(s.gpuW,' W'));
  const L=s.limits||{},sum=(L.gpu||0)+(L.cpu||0)+(L.cap||0),col={gpu:C_GPU,cpu:C_CPU,cap:'#8d96a3'};
  $('sLimit').classList.toggle('hidden',!sum);
  if(sum){const on=['gpu','cpu','cap'].filter(k=>L[k]);$('sLimBar').innerHTML=`<div class="stack">${on.map(k=>`<i style="flex:${L[k]};background:${col[k]}"></i>`).join('')}</div><div class="legend">${on.map(k=>`<span><i style="background:${col[k]}"></i>${t('limN')[k]} <b>${ltr(Math.round(L[k]/sum*100)+'%')}</b></span>`).join('')}</div>`}
  const p=s.pts||[],x=i=>{const m=Math.round(i*s.step/60);return m>=60?Math.floor(m/60)+':'+String(m%60).padStart(2,'0')+' h':m+' min'};
  const hasF=p.some(a=>a[0]!=null);$('sFpsC').classList.toggle('hidden',!hasF);$('sTempC').classList.toggle('hidden',p.length<2);
  if(hasF)lineChart($('sFps'),[{name:'FPS',color:C_ONE,vals:p.map(a=>a[0])}],{x,h:170});
  lineChart($('sTemp'),[{name:t('cpuS'),color:C_CPU,vals:p.map(a=>a[1])},{name:t('gpuS'),color:C_GPU,vals:p.map(a=>a[2])}],{x,unit:'°',h:170});
  confirmBtn($('sDel'),t('sDel'),t('sDelQ'),()=>{cur=null;sess=null;send({cmd:'sessionDel',v:s.id})});
}
// first click asks, second click within 4 s does it
function confirmBtn(b,label,ask,fn){b.textContent=label;b.dataset.armed='';b.onclick=()=>{if(b.dataset.armed){b.dataset.armed='';b.textContent=label;fn();return}
  b.dataset.armed='1';b.textContent=ask;setTimeout(()=>{if(b.dataset.armed){b.dataset.armed='';b.textContent=label}},4000)}}
$('sBackB').onclick=()=>{cur=null;renderSessions()};

// ---------------------------------------------------------------- dust detector (fans page)
let dustKey='';
function renderDust(s){
  const d=s.dust||{},key=lang+JSON.stringify(d);if(key===dustKey)return;dustKey=key;
  $('dustUnits').innerHTML=['gpu','cpu'].map(k=>{const u=d[k]||{state:'learning',days:0},st=u.state;
    return `<div class="dustU"><div><b>${t(k)}</b> <span class="pill ${st==='ok'?'ok':st==='watch'?'warn':st==='dusty'?'bad':''}">${t('dst')[st]}</span></div>
     <div>${st==='learning'?t('dLearn')(ltr(u.days),ltr(d.need||8)):t('dDeg')(u.deg)}</div>${st==='learning'?`<div class="bar"><i style="width:${u.days/(d.need||8)*100}%;background:var(--msi)"></i></div>`:''}
     ${u.temp!=null?`<small class="dim">${t('dLast')(u.temp,u.watts)}</small>`:''}</div>`}).join('');
  $('dustWhen').textContent=d.cleaned?t('cleanedOn')+': '+day(d.cleaned+'T12:00'):t('cleanedD');
  confirmBtn($('btnCleaned'),t('cleanedB'),t('cleanedQ'),()=>send({cmd:'cleaned'}));
}

// ---------------------------------------------------------------- alerts + updates
const alCfg=()=>Object.assign({enabled:true,sound:true,report:true,drives:true,dust:true,driver:true,self:true,cpu:90,gpu:85},(cfg&&cfg.alerts)||{});
function alSend(v){cfg.alerts=Object.assign(cfg.alerts||{},v);send({cmd:'alerts',v});renderAlertCfg()}
const AL_SW={swAl:'enabled',swAlS:'sound',swAlR:'report',swAlD:'drives',swAlU:'dust',swAlN:'driver',swAlA:'self'};
Object.entries(AL_SW).forEach(([id,k])=>$(id).onclick=()=>alSend({[k]:!alCfg()[k]}));
function renderAlertCfg(){if(!cfg)return;const a=alCfg();Object.entries(AL_SW).forEach(([id,k])=>sw(id,a[k]));
  $('alCpu').value=a.cpu;$('alCpuV').textContent=a.cpu+'°';$('alGpu').value=a.gpu;$('alGpuV').textContent=a.gpu+'°'}
[['alCpu','cpu'],['alGpu','gpu']].forEach(([id,k])=>{$(id).oninput=e=>$(id+'V').textContent=e.target.value+'°';$(id).onchange=e=>alSend({[k]:+e.target.value})});
function renderUpdates(s){const d=s.driver||{},u=s.update||{state:'off'},me=cfg?cfg.version:'',playing=(s.game||{}).playing;
  $('apText').textContent=u.state==='newer'?(playing&&u.setup?t('apGame'):t('apNew')(me,u.latest)):u.state==='downloading'?t('apDown')(u.pct):u.state==='installing'?t('apInst'):u.state==='ok'?t('apOk')(me):t('apSt')[u.state]+(u.error?': '+(/checksum mismatch/.test(u.error)?t('apSum'):/not approved yet/.test(u.error)?t('apWait'):/wrong signature/.test(u.error)?t('apBad'):/github is busy/.test(u.error)?t('apBusy'):/resolved|connect|timed out/i.test(u.error)?t('apNet'):ltr(u.error)):'');
  $('apNotes').textContent=u.state==='newer'&&u.notes||'';$('btnApI').classList.toggle('hidden',!u.latest||!['newer','error'].includes(u.state)||!!(playing&&u.setup));$('btnApI').textContent=t(u.setup?'apInstall':'apOpen');apSetup=u.setup;
  $('upText').textContent=d.error&&!d.latest?t('upErr'):!d.latest?t('upWait'):d.newer?t('upNew')(d.installed,d.latest):d.installed?t('upOk')(d.installed):ltr(d.latest);
  $('btnDrv').classList.toggle('hidden',!(d.newer&&d.page))}
$('btnChk').onclick=()=>{$('upText').textContent='…';send({cmd:'driverCheck'})};
$('btnApC').onclick=()=>{$('apText').textContent='…';send({cmd:'appCheck'})};
let apSetup=false;
$('btnApI').onclick=()=>{if(apSetup)$('btnApI').classList.add('hidden');send({cmd:apSetup?'appInstall':'appPage'})};
$('btnDrv').onclick=()=>send({cmd:'driverPage'});
let alKey='';
function renderAlerts(s){
  const l=(s.alerts||[]).filter(a=>!a.seen&&Date.now()-new Date(a.t)<2*864e5).slice(0,5),key=lang+JSON.stringify(l);
  if(key===alKey)return;alKey=key;
  $('alBox').classList.toggle('hidden',!l.length);
  $('alList').innerHTML=l.map(a=>`<div class="alRow"><b>${t('al')[a.k.split(':')[0]]||''}</b> <span>${ltr(esc(a.v))}${a.k.startsWith('driveFull')?' '+t('free'):''}</span><span class="dim">${when(a.t)}</span></div>`).join('');
}
$('alHide').onclick=()=>{$('alBox').classList.add('hidden');send({cmd:'alertsSeen'})};

// ---------------------------------------------------------------- wiring
const OPEN={library:openLibrary,power:openPower,storage:openStorage,sessions:openSessions};
function renderPage(s,tick){
  if(page==='dash'){render(s);renderAlerts(s)}else if(page==='fans'){renderFans(s);renderDust(s)}else if(page==='gaming')renderGame(s);
  else if(page==='power')renderPower(s,tick);else if(page==='storage')renderStorage(s);else if(page==='settings'){renderUpdates(s)}
}
window.onresize=()=>{if(page==='sessions'&&cur)renderSession(cur)};
setInterval(()=>{if(page==='power')send({cmd:'power'})},60000);
if(window.chrome&&chrome.webview){chrome.webview.addEventListener('message',e=>onMessage(e.data));send({cmd:'hello'})}
function onMessage(m){
  if(m.type==='state'){state=m.data;renderPage(state,true)}
  else if(m.type==='go')go(m.page);
  else if(m.type==='ended')ended(m);
  else if(m.type==='leftovers')leftovers(m);
  else if(m.type==='library'){lib=m.games;renderLibrary()}
  else if(m.type==='cover'){addCover(m)}
  else if(m.type==='played')played(m);
  else if(m.type==='power'){power=m;liveW=m.live.slice();lastBars='';page==='power'&&state&&renderPower(state)}
  else if(m.type==='games'){games=m.games;gamesKey='';page==='storage'&&state&&renderStorage(state)}
  else if(m.type==='sessions'){sess=m.sessions;page==='sessions'&&renderSessions()}
  else if(m.type==='session'){if(m.session){cur=m.session;renderSessions();document.querySelector('.main').scrollTop=0}}
  else if(m.type==='apps'){apps=m.apps;gKey='';state&&page==='gaming'&&renderGame(state)}
  else if(m.type==='config'){const first=!cfg;cfg=m.config;if(first||cfg.lang!==lang)setLang(cfg.lang,0);else{renderSettings();renderAlertCfg()}}
}
setLang('en',0);
