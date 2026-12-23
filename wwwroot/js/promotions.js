(() => {
 const $=s=>document.querySelector(s);
 document.addEventListener('DOMContentLoaded',()=>{
  const form=$('#promotionForm'),type=$('#npDiscountType'),value=$('#npDiscountValue');
  if(form&&type&&value){
    function preview(){const fixed=type.value==='fixed',cap=$('#npCap');cap.hidden=fixed;value.max=fixed?'999999.99':'80';$('#npPreviewAmount').textContent=(Number(value.value)||0)+(fixed?' JOD':'%');$('#npPreviewTitle').textContent=form.querySelector('[name="Form.Title"]').value||'Your offer'}
    form.addEventListener('input',preview);preview();
  }
  $('#npFilter')?.addEventListener('change',e=>{let count=0;document.querySelectorAll('.np-card').forEach(card=>{card.hidden=e.target.value!=='all'&&card.dataset.kind!=='any'&&card.dataset.kind!==e.target.value;if(!card.hidden)count++});$('#npNoMatches').hidden=count>0;});
  document.querySelectorAll('.np-copy').forEach(button=>button.addEventListener('click',async()=>{try{await navigator.clipboard.writeText(button.dataset.copy);button.textContent='Copied';setTimeout(()=>button.textContent='Copy',1500)}catch{const code=button.previousElementSibling;const range=document.createRange();range.selectNodeContents(code);const sel=getSelection();sel.removeAllRanges();sel.addRange(range);}}));
 });
})();