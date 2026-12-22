/* Presentation-only fallback. Never written to SQL or used by booking/payment APIs. */
(() => {
  const NX = window.NX;
  if (!NX) return;
  const label = (en, ar) => NX.i18n?.rtl ? ar : en;
  const date = new Intl.DateTimeFormat('en-CA', {timeZone:'Asia/Amman',year:'numeric',month:'2-digit',day:'2-digit'}).format(new Date());
  const spaces = [
    {id:'demo-amman',name:'Amman Studio',area:'Shmeisani',city:'Amman',price:12,desks:12,busyCount:3,rooms:0,freeRooms:0,hue:253,coverUrl:'/assets/about/workspaces.jpg'},
    {id:'demo-irbid',name:'Irbid Focus',area:'University Street',city:'Irbid',price:10,desks:8,busyCount:2,rooms:0,freeRooms:0,hue:188,coverUrl:'/assets/about/team-meeting.jpg'},
    {id:'demo-team',name:'NEXUS Team Studio',area:'Abdali',city:'Amman',price:18,desks:10,busyCount:4,rooms:0,freeRooms:0,hue:216,coverUrl:'/assets/about/workspaces.jpg'}
  ].map(s=>({...s,date,rating:null,instant:false,am:['Wi-Fi','Coffee'],demo:true}));
  const overview = {spaces:3,desks:30,experts:3,services:4,cities:['Amman','Irbid'],serviceNames:['Printing','Coffee','Wi-Fi','Maintenance'],minimumExpertRate:20,featuredExperts:[],averageRating:null,demo:true};
  const expertExamples = [
    ['Database specialist', 'Reviews slow SQL queries, indexes and execution plans.', 'مختص قواعد بيانات', 'براجع استعلامات SQL البطيئة والفهارس وخطط التنفيذ.'],
    ['Tech career coach', 'Helps junior developers improve their CV and plan their next step.', 'مرشد مهني بالتقنية', 'بساعد المطورين المبتدئين يرتّبوا سيرتهم ويخططوا للخطوة الجايّة.'],
    ['Full-stack developer', 'Reviews .NET and Angular projects and suggests what to improve first.', 'مطوّر Full-Stack', 'براجع مشاريع .NET وAngular وبقترح شو يتحسّن أول.']
  ];
  const preview = {...spaces[0],rating:null,detailsUrl:'#preview',desks:Array.from({length:12},(_,i)=>({id:'D'+(i+1),sqlId:null,name:'Desk '+(i+1),type:'desk',zone:i<6?'quiet':'social',capacity:1,price:12,busy:i<3,chooseUrl:null})),rooms:[],demo:true};
  function mark(id, active) {
    const section=document.getElementById(id);
    if (!section) return;
    section.dataset.demo=active?'true':'false';
    section.querySelector('.home-demo-notice')?.remove();
  }
  function explain(event) {
    event?.preventDefault();
    NX.toast?.(label('Booking is currently unavailable for this workspace. Browse available spaces.','الحجز غير متاح حاليًا لهذه المساحة. تصفّح المساحات المتاحة.'));
  }
  document.addEventListener('click',event=>{
    if(event.target.closest('#preview[data-demo="true"] #reserveDesk'))explain(event);
  },true);
  NX.HomeDemo={spaces,overview,preview,expertExamples,mark,explain,label};
})();
