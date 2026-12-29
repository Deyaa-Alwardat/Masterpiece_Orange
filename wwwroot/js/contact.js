(function () {
  "use strict";

  var form = document.getElementById("contactForm");
  var status = document.getElementById("contactFormStatus");
  if (!form || !status) return;

  var nameField = document.getElementById("contactName");
  var messageField = document.getElementById("contactMessage");
  [nameField, messageField].forEach(function (field) {
    field.addEventListener("input", function () {
      field.setCustomValidity("");
    });
  });

  form.addEventListener("submit", function (event) {
    event.preventDefault();
    nameField.setCustomValidity(
      nameField.value.trim().length < 2 ? "Enter your name." : "",
    );
    messageField.setCustomValidity(
      messageField.value.trim().length < 10
        ? "Please write at least 10 characters."
        : "",
    );
    if (!form.reportValidity()) return;

    var name = nameField.value.trim();
    var email = document.getElementById("contactEmail").value.trim();
    var topic = document.getElementById("contactTopic").value;
    var message = messageField.value.trim();
    var subject = "NEXUS contact: " + topic;
    var body = [
      "Name: " + name,
      "Email: " + email,
      "Topic: " + topic,
      "",
      message,
    ].join("\n");

    const T=window.NX.i18n?.t||((text)=>text);
    status.textContent = T('Gmail opens with your message ready. Review it there before sending.');
    window.open(window.NX.emailCompose({subject,body}), '_blank', 'noopener,noreferrer');
  });
})();

/* Direct contact actions; the original message form is unchanged. */
(function(){
  const address=document.getElementById('contactDirectEmail'),copy=document.getElementById('contactCopyAddress'),status=document.getElementById('contactCopyResult');
  if(!address||!copy)return;
  const email=window.NX.SUPPORT_EMAIL,t=text=>window.NX.i18n?.t(text)||text;
  address.textContent=email;address.href=window.NX.emailCompose();
  document.getElementById('contactOpenGmail').href=window.NX.emailCompose();
  copy.addEventListener('click',async()=>{try{await navigator.clipboard.writeText(email);status.textContent=t('Email address copied.');}catch{const range=document.createRange();range.selectNodeContents(address);const selection=window.getSelection();selection.removeAllRanges();selection.addRange(range);status.textContent=t('Select and copy the email address above.');}});
})();

/* Reuse the platform's accessible themed dropdown rather than the OS popup. */
(function(){
 const subject=document.getElementById('contactTopic');
 if(!subject)return;
 subject.setAttribute('data-nx-open-down','');
 if(window.NX?.FormControls){window.NX.FormControls.enhance(document.body);return;}
 const script=document.createElement('script');script.src='/js/workspace-controls.js?v=20261228-contact';script.defer=true;document.head.append(script);
})();