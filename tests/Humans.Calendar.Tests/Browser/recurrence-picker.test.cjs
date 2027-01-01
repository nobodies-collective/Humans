const assert = require('node:assert/strict');
const { test } = require('node:test');
const { readFileSync } = require('node:fs');
const { resolve } = require('node:path');
const vm = require('node:vm');

const view = readFileSync(resolve(__dirname,
    '../../../src/Sections/Humans.Calendar/Views/Shared/_CalendarEventForm.cshtml'), 'utf8');
const script = view.match(/<script[^>]*>([\s\S]*?)<\/script>/)[1];

function picker(rule = '') {
    const fields = {};
    for (const id of ['rec-freq', 'rec-interval', 'rec-until', 'rec-count', 'rec-month-nth',
        'rec-month-day', 'rec-ends-on', 'rec-ends-after', 'RecurrenceRule',
        'StartDate', 'rec-month-day-label', 'rec-month-nth-label']) {
        fields[id] = { value: '', checked: false, disabled: false,
            addEventListener() {} };
    }
    fields['rec-interval'].value = '1';
    fields['rec-count'].value = '10';
    fields.StartDate.value = '2126-06-01';
    fields.RecurrenceRule.value = rule;
    const allDay = { checked: false };
    const weekdays = ['MO', 'TU', 'WE', 'TH', 'FR', 'SA', 'SU'].map(value => ({ value, checked: false, addEventListener() {} }));
    const recurring = { value: 'false' };
    const hidden = { classList: { toggle() {} } };
    const warning = { shown: false, classList: { toggle(_, off) { warning.shown = !off; } } };
    const form = { querySelector: sel => sel === '[data-calendar-allday]' ? allDay : recurring,
        addEventListener(event, handler) { this[event] = handler; } };
    const root = { closest: () => form, contains: () => true,
        querySelectorAll: sel => sel === '[data-weekday]' ? weekdays : [], querySelector: sel => sel === '[data-rec=long]' ? warning : hidden,
        dataset: { dayNames: 'Sun|Mon|Tue|Wed|Thu|Fri|Sat', monthDay: '{0}',
            nth1: '{0}', nth2: '{0}', nth3: '{0}', nth4: '{0}', nthLast: '{0}' } };
    vm.runInNewContext(script, { document: {
        getElementById: id => id === 'calendar-recurrence' ? root : fields[id],
    } });
    return { fields, recurring, warning, change: () => form.change({ target: fields['rec-freq'] }) };
}

test('turning repeats off removes hidden numeric constraints without losing entered values', () => {
    const ui = picker();
    ui.fields['rec-freq'].value = 'DAILY';
    ui.fields['rec-ends-after'].checked = true;
    ui.fields['rec-interval'].value = '0';
    ui.fields['rec-count'].value = '0';
    ui.change();
    assert.equal(ui.fields['rec-interval'].disabled, false);
    assert.equal(ui.fields['rec-count'].disabled, false);
    ui.fields['rec-freq'].value = 'NONE';
    ui.change();
    assert.equal(ui.fields['rec-interval'].disabled, true);
    assert.equal(ui.fields['rec-count'].disabled, true);
    assert.equal(ui.fields['rec-interval'].value, '0');
    assert.equal(ui.fields['rec-count'].value, '0');
    ui.fields['rec-freq'].value = 'DAILY';
    ui.change();
    assert.equal(ui.fields['rec-interval'].disabled, false);
    assert.equal(ui.fields['rec-count'].disabled, false);
});

test('only the selected recurrence end condition participates in form validation', () => {
    const ui = picker();
    ui.fields['rec-freq'].value = 'WEEKLY';
    ui.fields['rec-ends-on'].checked = true;
    ui.change();
    assert.equal(ui.fields['rec-until'].disabled, false);
    assert.equal(ui.fields['rec-until'].required, true);
    assert.equal(ui.fields['rec-count'].disabled, true);
    ui.fields['rec-ends-on'].checked = false;
    ui.fields['rec-ends-after'].checked = true;
    ui.change();
    assert.equal(ui.fields['rec-until'].disabled, true);
    assert.equal(ui.fields['rec-until'].required, false);
    assert.equal(ui.fields['rec-count'].disabled, false);
    assert.equal(ui.fields['rec-count'].required, true);
    ui.fields['rec-ends-after'].checked = false;
    ui.change();
    assert.equal(ui.fields['rec-count'].disabled, true);
    assert.equal(ui.fields['rec-count'].required, false);
});

test('a repeat ends three months out unless told otherwise, and six months out at most', () => {
    const ui = picker();
    ui.fields['rec-freq'].value = 'DAILY';
    ui.fields['rec-ends-on'].checked = true;
    ui.change();
    assert.equal(ui.fields['rec-until'].value, '2126-09-01');
    assert.equal(ui.fields['rec-until'].max, '2126-12-01');
    assert.equal(ui.fields.RecurrenceRule.value, 'FREQ=DAILY;UNTIL=21260901T235959');
});

test('the warning starts a week past three months', () => {
    const ui = picker();
    ui.fields['rec-freq'].value = 'WEEKLY';
    ui.fields['rec-ends-after'].checked = true;
    ui.fields['rec-count'].value = '15'; // Last date 7 September.
    ui.change();
    assert.equal(ui.warning.shown, false);
    ui.fields['rec-count'].value = '16';
    ui.change();
    assert.equal(ui.warning.shown, true);
});

test('an old repeat the form cannot show stays as it is until the member chooses', () => {
    for (const rule of ['FREQ=YEARLY', 'FREQ=DAILY;BYDAY=MO,WE,FR;COUNT=12', 'FREQ=MONTHLY;BYDAY=1SA,3SA']) {
        const ui = picker(rule);
        assert.equal(ui.fields['rec-freq'].value, '');
        assert.equal(ui.fields['rec-freq'].required, true);
        assert.equal(ui.fields.RecurrenceRule.value, rule);
        ui.fields['rec-freq'].value = 'NONE';
        ui.change();
        assert.equal(ui.fields.RecurrenceRule.value, '');
    }
});

test('a repeat the form can show opens filled in', () => {
    for (const rule of ['FREQ=MONTHLY;BYDAY=1SA;COUNT=3', 'FREQ=WEEKLY;INTERVAL=2;BYDAY=MO,WE;COUNT=3']) {
        const ui = picker(rule);
        assert.notEqual(ui.fields['rec-freq'].value, '');
        assert.equal(ui.fields.RecurrenceRule.value, rule);
    }
    assert.equal(picker('FREQ=WEEKLY').fields['rec-freq'].value, 'WEEKLY');
});
