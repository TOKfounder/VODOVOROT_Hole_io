mergeInto(LibraryManager.library, {
    Vodovorot_RefreshPayments: function() {
        if (typeof InitPayments === 'function') InitPayments(true);
    },
    Vodovorot_RequestLegends: function(requestId, top, around, auth) {
        if (typeof GetLeaderboard === 'function') GetLeaderboard('BestPlayers', top, around, 'small', !!auth, requestId);
    }
});
