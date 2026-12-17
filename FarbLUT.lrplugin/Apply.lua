local T = import "LrTasks"
local F = import "LrFileUtils"
local P = import "LrPathUtils"
local D = import "LrDialogs"
local Export = import "LrExportSession"
local Progress = import "LrProgressScope"
local App = import "LrApplication"

local function render(photo, dir, preview)
    local settings = {
        LR_export_destinationType = "specificFolder",
        LR_export_destinationPathPrefix = dir,
        LR_export_useSubfolder = false, LR_renamingTokensOn = false,
        LR_collisionHandling = "rename", LR_reimportExportedPhoto = false,
        LR_export_colorSpace = "sRGB", LR_format = preview and "JPEG" or "TIFF",
        LR_export_bitDepth = preview and 8 or 16, LR_jpeg_quality = 0.96,
        LR_tiff_compressionMethod = "compressionMethod_None",
        LR_size_doConstrain = preview, LR_size_resizeType = "longEdge",
        LR_size_maxWidth = 1600, LR_size_maxHeight = 1600,
        LR_size_units = "pixels", LR_size_doNotEnlarge = true,
        LR_outputSharpeningOn = false, LR_useWatermark = false,
    }
    local session = Export { photosToExport = {photo}, exportSettings = settings }
    for _, rendition in session:renditions() do
        local ok, path = rendition:waitForRender()
        if not ok then error(tostring(path)) end
        return path
    end
    error("Lightroom hat kein Bild ausgegeben.")
end

T.startAsyncTask(function()
    local cat = App.activeCatalog()
    local first = cat:getTargetPhoto()
    if not first then D.message("FarbLUT", "Bitte zuerst ein Foto auswählen.") return end
    local photos = cat:getTargetPhotos()
    local job, progress
    local function run(mode)
        local exe = P.child(_PLUGIN.path, "FarbLUT.exe")
        if not F.exists(exe) then error("FarbLUT.exe fehlt im Plugin-Ordner.") end
        local status = T.execute('""' .. exe .. '" "' .. job .. '" ' .. mode .. '"')
        if status ~= 0 then
            local err = P.child(job,"error.txt")
            if F.exists(err) then error(F.readFile(err)) end
            error("FarbLUT.exe konnte nicht ausgeführt werden (" .. tostring(status) .. ").")
        end
    end
    local ok, msg = T.pcall(function()
        local tmp = F.chooseUniqueFileName(P.child(P.getStandardFilePath("temp"), "FarbLUT-" .. os.time()))
        F.createDirectory(tmp)
        assert(F.exists(tmp) == "directory", "Temporärer Ordner konnte nicht erstellt werden.")
        job = tmp
        local preview = render(first,job,true)
        local prefs = (import "LrPrefs").prefsForPlugin()
        local folder = P.child(job,"folder.txt")
        if prefs.root and prefs.root ~= "" then
            local file = assert(io.open(folder,"wb"))
            file:write(prefs.root)
            file:close()
        end
        run("choose " .. #photos)
        if F.exists(folder) then prefs.root = F.readFile(folder) end
        F.delete(preview)
        if not F.exists(P.child(job,"plan.txt")) then return end
        local ext = F.readFile(P.child(job,"type.txt"))
        assert(ext == "tif" or ext == "jpg" or ext == "png", "Ungültiges Ausgabeformat")
        progress = Progress { title = "FarbLUT – " .. ext:upper() .. "-Kopien erstellen" }
        local results, errors = {}, {}
        for i,photo in ipairs(photos) do
            if progress:isCanceled() then break end
            local src = photo:getRawMetadata("path")
            progress:setCaption(i .. " / " .. #photos .. "   " .. P.leafName(src))
            local dir = P.child(job,"bild" .. i)
            local success, problem = T.pcall(function()
                F.createDirectory(dir)
                assert(F.exists(dir) == "directory", "Kein Arbeitsordner verfügbar.")
                render(photo,dir,false)
                run("apply " .. i)
                local dest = F.chooseUniqueFileName(P.removeExtension(src) .. "-LUT." .. ext)
                assert(F.copy(P.child(job,"result" .. i .. "." .. ext),dest), "Schreiben fehlgeschlagen: " .. dest)
                F.delete(P.child(job,"result" .. i .. "." .. ext))
                local added
                cat:withWriteAccessDo("FarbLUT importieren", function()
                    added = cat:addPhoto(dest)
                end)
                assert(added, "Datei gespeichert, Import fehlgeschlagen: " .. dest)
                table.insert(results,added)
            end)
            if not success then table.insert(errors,P.leafName(src) .. " – " .. tostring(problem)) end
            if F.exists(dir) then F.delete(dir) end
            progress:setPortionComplete(i,#photos)
        end
        progress:done()
        progress = nil
        if #results > 0 then T.pcall(function() cat:setSelectedPhotos(results[1],results) end) end
        D.message("FarbLUT", #results .. " von " .. #photos .. " Kopien importiert.\nIm Originalordner unter …-LUT." .. ext .. " zu finden.\n" .. table.concat(errors,"\n",1,math.min(5,#errors)), #errors>0 and "warning" or "info")
    end)
    if progress then progress:done() end
    if job then F.delete(job) end
    if not ok then D.message("FarbLUT",tostring(msg),"critical") end
end)