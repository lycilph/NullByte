(function () {
    'use strict';

    const PROGRAMS = [
        {
            id: 'nuke',
            name: 'NUKE',
            theme: 'One key. Every door.',
            effect: 'Grants root access once enough ports are open.',
            kind: 'root',
            kindLabel: 'Root',
            price: 100,
            image: 'assets/darkweb/nuke.svg',
            accent: '#FB7185'
        },
        {
            id: 'network-map',
            name: 'Network Map Software',
            theme: 'See the whole board.',
            effect: 'Unlocks the discovered network map.',
            kind: 'network',
            kindLabel: 'Recon',
            price: 500,
            image: 'assets/darkweb/network-map.svg',
            accent: '#4ADE80'
        },
        {
            id: 'brutessh',
            name: 'BruteSSH',
            theme: 'Force the front door.',
            effect: 'Opens SSH ports.',
            kind: 'port',
            kindLabel: 'Port opener',
            price: 1000,
            image: 'assets/darkweb/brutessh.svg',
            accent: '#A3E635'
        },
        {
            id: 'ftpcrack',
            name: 'FTPCrack',
            theme: 'Break the file vault.',
            effect: 'Opens FTP ports.',
            kind: 'port',
            kindLabel: 'Port opener',
            price: 10000,
            image: 'assets/darkweb/ftpcrack.svg',
            accent: '#FBBF24'
        },
        {
            id: 'relaysmtp',
            name: 'relaySMTP',
            theme: 'Bounce the mail relay.',
            effect: 'Opens SMTP ports.',
            kind: 'port',
            kindLabel: 'Port opener',
            price: 50000,
            image: 'assets/darkweb/relaysmtp.svg',
            accent: '#FB923C'
        },
        {
            id: 'httpworm',
            name: 'HTTPWorm',
            theme: 'Crawl every web port.',
            effect: 'Opens HTTP ports.',
            kind: 'port',
            kindLabel: 'Port opener',
            price: 250000,
            image: 'assets/darkweb/httpworm.svg',
            accent: '#22D3EE'
        },
        {
            id: 'sqlinject',
            name: 'SQLInject',
            theme: 'Poison the database.',
            effect: 'Opens SQL ports.',
            kind: 'port',
            kindLabel: 'Port opener',
            price: 1500000,
            image: 'assets/darkweb/sqlinject.svg',
            accent: '#C084FC'
        }
    ];

    const PRESETS = {
        starting: {
            money: 4000,
            owned: [],
            hint: 'Starting out: $4,000.00 — NUKE, Network Map Software and BruteSSH are within reach.',
            status: 'Fresh account: $4,000.00 available. Three programs are affordable.'
        },
        established: {
            money: 142650,
            owned: ['network-map', 'brutessh'],
            hint: 'Established: 2 owned — relaySMTP is affordable, HTTPWorm and SQLInject are not.',
            status: '2 of 7 programs owned. Balance $142,650.00.'
        },
        broke: {
            money: 40,
            owned: [],
            hint: 'Broke: $40.00 — every listing is out of reach until you earn more.',
            status: 'Insufficient funds for every program. Earn money in the Workspace terminal.'
        }
    };

    const state = {
        preset: 'established',
        money: 0,
        owned: new Set(),
        status: '',
        statusKind: 'info'
    };

    const renderers = [];
    let started = false;

    function formatMoney(value) {
        return '$' + Math.round(value).toLocaleString('en-US');
    }

    function formatMoneyExact(value) {
        return '$' + Number(value).toLocaleString('en-US', {
            minimumFractionDigits: 2,
            maximumFractionDigits: 2
        });
    }

    function find(id) {
        return PROGRAMS.find(program => program.id === id) || null;
    }

    function getState() {
        return {
            preset: state.preset,
            money: state.money,
            owned: new Set(state.owned),
            status: state.status,
            statusKind: state.statusKind,
            programs: PROGRAMS
        };
    }

    function isOwned(id) {
        return state.owned.has(id);
    }

    function canAfford(program) {
        return state.money >= program.price;
    }

    function updateChrome() {
        document.querySelectorAll('.js-wallet').forEach(function (node) {
            node.textContent = formatMoneyExact(state.money);
        });
        document.querySelectorAll('.js-owned-count').forEach(function (node) {
            node.textContent = String(state.owned.size);
        });

        const hint = document.getElementById('toolbarHint');
        if (hint) {
            hint.textContent = PRESETS[state.preset].hint;
        }

        document.querySelectorAll('#stateButtons button').forEach(function (button) {
            const active = button.dataset.state === state.preset;
            button.classList.toggle('is-active', active);
            button.setAttribute('aria-pressed', active ? 'true' : 'false');
        });

        const status = document.getElementById('statusText');
        if (status) {
            status.textContent = state.status;
            status.className = 'dw-status is-' + state.statusKind;
        }
    }

    function emit() {
        updateChrome();
        const snapshot = getState();
        renderers.forEach(function (render) {
            render(snapshot);
        });
    }

    function applyPreset(name, quiet) {
        const preset = PRESETS[name];
        if (!preset) {
            return;
        }
        if (!quiet) {
            state.preset = name;
            state.money = preset.money;
            state.owned = new Set(preset.owned);
            state.status = preset.status;
            state.statusKind = 'info';
        }
        emit();
    }

    function buy(id) {
        const program = find(id);
        if (!program) {
            return;
        }
        if (state.owned.has(id)) {
            state.status = program.name + ' is already owned.';
            state.statusKind = 'info';
            emit();
            return;
        }
        if (state.money < program.price) {
            state.status = 'Insufficient funds for ' + program.name + ' — ' +
                formatMoney(program.price - state.money) + ' short.';
            state.statusKind = 'error';
            emit();
            return;
        }
        state.money -= program.price;
        state.owned.add(id);
        state.status = program.name + ' acquired for ' + formatMoney(program.price) + '.';
        state.statusKind = 'success';
        emit();
    }

    function onRender(render) {
        if (typeof render === 'function') {
            renderers.push(render);
        }
    }

    function start() {
        if (started) {
            return;
        }
        started = true;

        document.querySelectorAll('#stateButtons button').forEach(function (button) {
            button.addEventListener('click', function () {
                applyPreset(button.dataset.state);
            });
        });

        applyPreset('established');
    }

    window.DarkWebStore = {
        programs: PROGRAMS,
        formatMoney: formatMoney,
        formatMoneyExact: formatMoneyExact,
        getState: getState,
        isOwned: isOwned,
        canAfford: canAfford,
        buy: buy,
        onRender: onRender,
        start: start
    };
})();
