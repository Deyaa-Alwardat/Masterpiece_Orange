from playwright.sync_api import sync_playwright
B="http://localhost:8765/"
S="/tmp/claude-0/-home-claude/30184638-2a26-5e69-b652-5cb44cd86bdf/scratchpad/shots/"
roles={"user":"user-dashboard","expert":"expert-dashboard","owner":"owner-dashboard","company":"company-dashboard","admin":"admin-dashboard"}
with sync_playwright() as p:
    b=p.chromium.launch(); pg=b.new_page(viewport={"width":1280,"height":900})
    errs=[]; pg.on("pageerror",lambda e:errs.append(pg.url+" "+str(e)))
    for r,start in roles.items():
        pg.goto(B+f"pages/{start}.html"); pg.wait_for_timeout(900)
        links=pg.eval_on_selector_all(".portal-side .side-link","els=>els.map(e=>e.getAttribute('href'))")
        bad=[]
        for h in links:
            pg.goto(B+"pages/"+h.split("/")[-1]); pg.wait_for_timeout(700)
            body=pg.inner_text("body")
            cur=pg.locator(".portal-side [aria-current=page]").count()
            if "went wrong" in body.lower() or "do not have access" in body.lower() or cur!=1: bad.append((h,cur,body[:80]))
        print(r,len(links),"links; problems:",bad)
    for pgn in ["user-feedback","expert-feedback","owner-feedback","admin-feedback","expert-saved","company-saved","company-feedback","user-saved"]:
        pg.goto(B+f"pages/{pgn}.html"); pg.wait_for_timeout(900); pg.screenshot(path=S+pgn+".png")
    # heart for expert on space page + save
    pg.goto(B+"pages/expert-dashboard.html"); pg.wait_for_timeout(500)
    pg.goto(B+"pages/space.html?id=s1"); pg.wait_for_timeout(1000)
    print("expert fav btn", pg.locator("#favBtn").count())
    print(errs)
