mergeInto(LibraryManager.library, {
    RoundMap_ReadCatalog: function () {
        var catalog = document.getElementById('vodovorot-round-catalog');
        if (!catalog || !catalog.textContent) return 0;

        var json = catalog.textContent;
        var size = lengthBytesUTF8(json) + 1;
        var buffer = _malloc(size);
        stringToUTF8(json, buffer, size);
        return buffer;
    }
});
