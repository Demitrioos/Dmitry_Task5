const all = document.querySelector('#all');
const rows = document.querySelectorAll('input[name="ids"]');
const buttons = document.querySelectorAll('button[name="operation"]:not([value="unverified"])');

function updateToolbar() {
    const count = document.querySelectorAll('input[name="ids"]:checked').length;
    all.checked = count === rows.length;
    all.indeterminate = count > 0 && count < rows.length;
    for (const button of buttons)
        button.disabled = count === 0;
}

all.onchange = function () {
    for (const row of rows)
        row.checked = all.checked;
    updateToolbar();
};

for (const row of rows)
    row.onchange = updateToolbar;

updateToolbar();
