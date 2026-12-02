// H1: the home page's contact form writes the message the clinic receives in WhatsApp or Instagram.
const { test } = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');

const source = fs.readFileSync(path.join(__dirname, '../SafyaClinic.Web/wwwroot/js/home-contact.js'), 'utf8');
const sandbox = {};
sandbox.globalThis = sandbox;
vm.runInNewContext(source, sandbox);
const { compose, whatsAppUrl } = sandbox.HomeContact;

test('the message says who wrote and how to reach them, then the message', () => {
  assert.equal(
    compose({ name: 'Name', phone: 'Phone' }, '  Mona Adel ', ' 01012345678', ' I would like to book. \n'),
    'Name: Mona Adel\nPhone: 01012345678\n\nI would like to book.');
});

test('Arabic labels and text are kept as written', () => {
  assert.equal(
    compose({ name: 'الاسم', phone: 'رقم الهاتف' }, 'منى', '01012345678', 'أريد حجز موعد'),
    'الاسم: منى\nرقم الهاتف: 01012345678\n\nأريد حجز موعد');
});

test('the WhatsApp link carries the message, encoded', () => {
  assert.equal(
    whatsAppUrl('https://wa.me/201000000000', 'Name: Mona\nPhone: 010\n\nHi & thanks?'),
    'https://wa.me/201000000000?text=Name%3A%20Mona%0APhone%3A%20010%0A%0AHi%20%26%20thanks%3F');
});
