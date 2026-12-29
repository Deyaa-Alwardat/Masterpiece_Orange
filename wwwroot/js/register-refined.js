/* Copy and decorative icons only. No authentication, validation or OTP changes. */
(() => {
  document.addEventListener('DOMContentLoaded', () => {
    if (document.body.dataset.authPage !== 'register') return;
    const root = document.querySelector('#authRoot');
    const stage = document.querySelector('#stage');
    if (!root || !stage) return;
    const ar = () => document.documentElement.lang.startsWith('ar');
    const words = (en, arabic) => ar() ? arabic : en;
    const icons = {user:'user',expert:'briefcase',owner:'building',company:'users'};
    const titles = {
      details:['Your next chapter starts here.','خطوتك القادمة تبدأ هنا.'],
      security:['A little privacy. A lot of possibility.','بداية آمنة. وإمكانات أكبر.'],
      documents:['Let your experience speak.','خلّي خبرتك تحكي عنك.'],
      email:['One last step. Your space awaits.','خطوة أخيرة. ومساحتك بانتظارك.']
    };
    function paint() {
      const form = root.querySelector('form');
      if (!form) return;
      const title = form.querySelector('.form-title');
      if (title) {title.setAttribute('data-no-i18n','');title.textContent=words('Create your account','أنشئ حسابك');}
      const progress = form.querySelector('.register-progress');
      const chooser = form.querySelector('.register-role-slot');
      if (progress && chooser && progress.nextElementSibling !== chooser) chooser.before(progress);
      for (const button of document.querySelectorAll('#orbitNav .pt')) {
        const dot = button.querySelector('.pt-dot');
        if (dot && !dot.querySelector('svg')) dot.innerHTML=window.NX.ic(icons[button.dataset.r] || 'user');
      }
      const heading = stage.querySelector('.sp-head h1');
      const subtitle = stage.querySelector('.sp-head p');
      const step = stage.dataset.step || 'details';
      if (heading) heading.textContent=words(...titles[step]);
      if (step === 'details' && subtitle) subtitle.textContent=words('A place to work. People to grow with. Choose the account that fits your day.','مساحة للعمل، وأشخاص يدعمون تطوّرك. اختر الحساب المناسب ليومك.');
    }
    paint();
    new MutationObserver(paint).observe(root,{childList:true});
    document.addEventListener('nx:registration-step',paint);
  });
})();
