// --- Navigation ---
document.querySelectorAll('.nav-btn').forEach(btn => {
    btn.addEventListener('click', () => {
        document.querySelectorAll('.nav-btn').forEach(b => b.classList.remove('active'));
        document.querySelectorAll('.section').forEach(s => s.classList.remove('active'));
        btn.classList.add('active');
        document.getElementById(btn.dataset.section).classList.add('active');

        const section = btn.dataset.section;
        if (section === 'books') loadBooks();
        if (section === 'members') loadMembers();
        if (section === 'loans') loadMembersForSelect();
        if (section === 'reservations') loadBooksForSelect();
    });
});

document.getElementById('modal-close').addEventListener('click', closeModal);
document.getElementById('modal').addEventListener('click', (e) => {
    if (e.target === e.currentTarget) closeModal();
});

// --- Init ---
loadBooks();
