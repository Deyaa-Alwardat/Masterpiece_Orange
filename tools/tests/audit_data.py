from playwright.sync_api import sync_playwright
B="http://localhost:8765/pages/"
with sync_playwright() as p:
    b=p.chromium.launch(); pg=b.new_page()
    errs=[]; pg.on("pageerror",lambda e:errs.append(str(e)))
    R=[]
    def chk(name,ok,info=""): R.append((("PASS" if ok else "FAIL"),name,info))
    # ---- user flows
    pg.goto(B+"user-dashboard.html"); pg.wait_for_timeout(1000)
    u=pg.evaluate("""async()=>{const A=NX.Api,o={};const d=NX.addDays(NX.todayISO,5),near=NX.addDays(NX.todayISO,0);
      const sv=await A.space('s2',d);const T=sv.desks.filter(x=>!x.busy).slice(0,2).map(x=>x.id);
      const w0=(await A.wallet()).balance;
      const bk=await A.bookSpace({spaceId:'s2',deskIds:T,date:d,durationType:'daily',services:['hospitality'],method:'wallet',idempotencyKey:'au1'});
      const again=await A.bookSpace({spaceId:'s2',deskIds:T,date:d,durationType:'daily',services:['hospitality'],method:'wallet',idempotencyKey:'au1'});
      o.idem=bk.id===again.id;
      o.fee=[bk.baseFee,bk.commission,bk.servicesFee,bk.fee,bk.rate];
      o.w1=(await A.wallet()).balance; o.w0=w0;
      o.status=bk.status; // s2 instant true
      const c=await A.cancelBooking(bk.id); o.refunded=c.refunded; o.w2=(await A.wallet()).balance;
      // late cancel (today): not refundable
      const sv0=await A.space('s2',near);const T0=sv0.desks.find(x=>!x.busy);
      if(T0){const b2=await A.bookSpace({spaceId:'s2',deskIds:[T0.id],date:near,durationType:'daily',method:'wallet',idempotencyKey:'au2'});const w=(await A.wallet()).balance;const c2=await A.cancelBooking(b2.id);o.late=[c2.refunded,(await A.wallet()).balance-w,b2.fee]}
      // past date
      try{await A.bookSpace({spaceId:'s2',deskIds:[T[0]],date:NX.addDays(NX.todayISO,-1),durationType:'daily',method:'wallet'});o.past='booked'}catch(e){o.past=e.message}
      try{await A.bookSpace({spaceId:'s2',deskIds:[T[0]],date:NX.addDays(NX.todayISO,400),durationType:'daily',method:'wallet'});o.far='booked'}catch(e){o.far=e.message}
      try{await A.bookSpace({spaceId:'s2',deskIds:[T[0]],date:d,durationType:'daily',method:'invoice'});o.inv='booked'}catch(e){o.inv=e.message}
      // wallet vs transactions
      const w=await A.wallet(); const sum=Math.round(w.transactions.reduce((a,t)=>a+t.amount,0)*100)/100; o.walletSum=[w.balance,sum];
      return o}""")
    print(u)
    chk("idempotency",u["idem"])
    chk("fee = base+commission+services (2 desks x 9 JOD base)",u["fee"][0]==18 and abs(u["fee"][3]-(u["fee"][0]+u["fee"][1]+u["fee"][2]))<0.01 and abs(u["fee"][1]-round(u["fee"][0]*u["fee"][4])/100)<0.011,str(u["fee"]))
    chk("wallet charged once",abs((u["w0"]-u["w1"])-u["fee"][3])<0.01)
    chk("full refund when early",u["refunded"] is True and abs(u["w2"]-u["w0"])<0.01)
    chk("no refund inside window",u.get("late",[None])[0] is False and abs(u["late"][1])<0.01, str(u.get("late")))
    chk("past date rejected","future" in u["past"].lower(),u["past"])
    chk("beyond window rejected","days ahead" in u["far"],u["far"])
    chk("user cannot use invoice","Card payments" in u["inv"],u["inv"])
    chk("wallet = sum(transactions)",abs(u["walletSum"][0]-u["walletSum"][1])<0.01,str(u["walletSum"]))
    # ---- owner access control / earnings
    pg.goto(B+"owner-dashboard.html"); pg.wait_for_timeout(1000)
    o=pg.evaluate("""async()=>{const A=NX.Api,o={};const e=await A.earnings();
      o.net=e.items.every(i=>Math.abs(i.net-(i.gross-i.cut))<0.01);
      o.noCancelled=!(await A.bookings()).filter(b=>b.status==='cancelled').some(b=>e.items.some(i=>i.id===b.id));
      try{await A.cancelBooking('B-1')}catch(x){o.other=x.message} 
      const bs=await A.bookings();o.mineOnly=bs.every(b=>b.ownerEmail===NX.Auth.user().email);
      try{await A.bookSpace({spaceId:'s1',deskIds:['T05'],date:NX.addDays(NX.todayISO,3),durationType:'daily',method:'wallet'});o.book='booked'}catch(x){o.book=x.message}
      return o}""")
    print(o)
    chk("owner net = gross - commission",o["net"]); chk("cancelled excluded from earnings",o["noCancelled"]); chk("owner sees only own bookings",o["mineOnly"]); chk("owner cannot book",'access' in o["book"],o["book"])
    # ---- admin consistency
    pg.goto(B+"admin-dashboard.html"); pg.wait_for_timeout(1000)
    a=pg.evaluate("""async()=>{const A=NX.Api;const s=await A.adminStats(),f=await A.adminFinance();
      const gm=Math.round(f.reduce((x,r)=>x+r.gross,0)*100)/100, rv=Math.round(f.reduce((x,r)=>x+r.cut,0)*100)/100;return {gmv:[s.gmv,gm],rev:[s.revenue,rv]}}""")
    print(a); chk("admin GMV = finance rows",abs(a["gmv"][0]-a["gmv"][1])<0.01); chk("admin revenue = finance commissions",abs(a["rev"][0]-a["rev"][1])<0.01)
    # ---- consult flow + company invoice
    pg.goto(B+"company-dashboard.html"); pg.wait_for_timeout(1000)
    c=pg.evaluate("""async()=>{const A=NX.Api,o={};const ex=(await A.experts()).find(e=>e.status!=='x');
      const slots=await A.expertSlots(ex.id);const s=slots[0];
      const r=await A.bookConsult({expertId:ex.id,date:s.date,time:s.time,mode:'online',topic:'Audit test topic here'});o.req=[r.status,r.paymentStatus,r.fee,r.baseFee,r.commission];
      try{await A.payConsult(r.id,{method:'invoice'});o.early='paid'}catch(e){o.early=e.message}
      return o}""")
    print(c); chk("cannot pay before expert approves","approve" in c["early"],c["early"])
    print("\n".join(f"{a} {b} {c}" for a,b,c in R)); print(errs)
