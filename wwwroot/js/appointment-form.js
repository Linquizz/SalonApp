(function () {
    const workSelect = document.getElementById('WorkTypeId');
    const masterSelect = document.getElementById('MasterId');
    const startInput = document.getElementById('Start');
    const endDisplay = document.getElementById('EndDisplay');
    const durationInfo = document.getElementById('DurationInfo');
    const clientSelect = document.getElementById('ClientId');
    const form = document.getElementById('appointmentForm');

    function pad(n) { return String(n).padStart(2, '0'); }

    function formatDate(d) {
        return pad(d.getDate()) + '.' + pad(d.getMonth() + 1) + '.' + d.getFullYear() +
            ' ' + pad(d.getHours()) + ':' + pad(d.getMinutes());
    }

    function recalcEnd() {
        const option = workSelect.options[workSelect.selectedIndex];
        const minutes = option ? parseInt(option.dataset.duration || '0', 10) : 0;

        durationInfo.textContent = minutes > 0 ? 'Продолжительность услуги: ' + minutes + ' мин' : '';

        if (!startInput.value || !minutes) {
            endDisplay.value = '';
            return;
        }

        const start = new Date(startInput.value);
        if (isNaN(start.getTime())) {
            endDisplay.value = '';
            return;
        }

        endDisplay.value = formatDate(new Date(start.getTime() + minutes * 60000));
    }

    const allMasters = Array.from(masterSelect.options)
        .filter(o => o.value)
        .map(o => ({
            value: o.value,
            text: o.text,
            specialties: (o.dataset.specialties || '').split(',').filter(Boolean)
        }));

    function addOption(select, value, text, disabled) {
        const o = document.createElement('option');
        o.value = value;
        o.textContent = text;
        if (disabled) o.disabled = true;
        select.appendChild(o);
    }

    function rebuildMasters() {
        const workOption = workSelect.options[workSelect.selectedIndex];
        const specialty = workOption ? (workOption.dataset.specialty || '') : '';
        const previous = masterSelect.value;

        masterSelect.innerHTML = '';

        if (!specialty) {
            addOption(masterSelect, '', '— сначала выберите вид работы —');
            masterSelect.disabled = true;
            return;
        }

        masterSelect.disabled = false;
        const suitable = allMasters.filter(m => m.specialties.includes(specialty));
        addOption(masterSelect, '', suitable.length ? '— выберите мастера —' : '— нет мастеров с нужной специальностью —');
        suitable.forEach(m => addOption(masterSelect, m.value, m.text));

        if (previous && suitable.some(m => m.value === previous)) {
            masterSelect.value = previous;
        }
    }

    workSelect.addEventListener('change', () => { recalcEnd(); rebuildMasters(); });
    startInput.addEventListener('input', recalcEnd);
    startInput.addEventListener('change', recalcEnd);
    recalcEnd();
    rebuildMasters();

    const token = form.querySelector('input[name="__RequestVerificationToken"]').value;

    function escapeHtml(text) {
        const div = document.createElement('div');
        div.textContent = text;
        return div.innerHTML;
    }

    async function submitModal(modalId, formId, onSuccess) {
        const modalForm = document.getElementById(formId);
        const errorBox = modalForm.querySelector('.modal-errors');
        errorBox.classList.add('d-none');

        const data = new FormData(modalForm);
        data.append('__RequestVerificationToken', token);

        let response, result;
        try {
            response = await fetch(modalForm.dataset.url, { method: 'POST', body: data });
            result = await response.json();
        } catch (e) {
            errorBox.textContent = 'Не удалось сохранить. Проверьте соединение и попробуйте ещё раз.';
            errorBox.classList.remove('d-none');
            return;
        }

        if (!response.ok || !result.ok) {
            const errors = result.errors || ['Ошибка сохранения'];
            errorBox.innerHTML = errors.map(e => '<div>' + escapeHtml(e) + '</div>').join('');
            errorBox.classList.remove('d-none');
            return;
        }

        onSuccess(result);
        modalForm.reset();
        bootstrap.Modal.getInstance(document.getElementById(modalId)).hide();
    }

    document.getElementById('clientModalSave').addEventListener('click', () => {
        submitModal('clientModal', 'clientModalForm', client => {
            const option = new Option(client.name, client.id, true, true);
            clientSelect.add(option);
            clientSelect.value = client.id;
        });
    });

    document.getElementById('workModalSave').addEventListener('click', () => {
        submitModal('workModal', 'workModalForm', work => {
            const option = new Option(work.name + ' (' + work.duration + ' мин)', work.id, true, true);
            option.dataset.duration = work.duration;
            option.dataset.specialty = work.specialtyId;
            workSelect.add(option);
            workSelect.value = work.id;
            recalcEnd();
            rebuildMasters();
        });
    });
})();
