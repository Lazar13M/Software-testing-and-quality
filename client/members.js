async function loadMembers() {
    try {
        const members = await api('/members');
        renderMembers(members);
    } catch (err) {
        showToast(err.message, 'error');
    }
}

function renderMembers(members) {
    const container = document.getElementById('members-list');
    container.textContent = '';
    if (!members.length) {
        const empty = document.createElement('div');
        empty.className = 'empty-state';
        empty.textContent = 'No members found.';
        container.appendChild(empty);
        return;
    }
    members.forEach(m => {
        const card = document.createElement('div');
        card.className = 'card';

        const name = document.createElement('h3');
        name.textContent = m.fullName;
        card.appendChild(name);

        const email = document.createElement('p');
        email.innerHTML = '<strong>Email:</strong> ' + escapeHtml(m.email);
        card.appendChild(email);

        const since = document.createElement('p');
        since.innerHTML = '<strong>Member since:</strong> ' + escapeHtml(formatDate(m.membershipDate));
        card.appendChild(since);

        container.appendChild(card);
    });
}

function showAddMemberForm() {
    openModal('Add New Member', `
        <form id="add-member-form">
            <div class="form-group">
                <label for="member-name">Full Name</label>
                <input type="text" id="member-name" required>
            </div>
            <div class="form-group">
                <label for="member-email">Email</label>
                <input type="email" id="member-email" required>
            </div>
            <button type="submit" class="btn btn-primary" style="width:100%">Add Member</button>
        </form>
    `);
    document.getElementById('add-member-form').addEventListener('submit', async (e) => {
        e.preventDefault();
        try {
            await api('/members', {
                method: 'POST',
                body: JSON.stringify({
                    fullName: document.getElementById('member-name').value,
                    email: document.getElementById('member-email').value,
                }),
            });
            closeModal();
            showToast('Member added successfully!');
            loadMembers();
        } catch (err) {
            showToast(err.message, 'error');
        }
    });
}

document.getElementById('btn-add-member').addEventListener('click', showAddMemberForm);
