local F = import "LrFileUtils"
local P = import "LrPathUtils"
local T = import "LrTasks"
local D = import "LrDialogs"
local bind = (import "LrView").bind
local prefs = (import "LrPrefs").prefsForPlugin()
local filter = {}
filter.exportPresetFields = {
    { key="farbPath", default="" },
    { key="farbStrength", default=100 },
}

local function scan(p)
    local root = prefs.root
    local items = {{ title="LUT auswählen …", value="" }}
    local found = false
    if root and F.exists(root) == "directory" then
        local prefix = root:gsub("[/\\]+$", "")
        for path in F.recursiveFiles(root) do
            local lower = path:lower()
            if lower:match("%.cube$") or lower:match("%.lut$") then
                table.insert(items,{title=path:sub(#prefix+2),value=path})
                if path == p.farbPath then found=true end
            end
        end
        table.sort(items,function(a,b)
            if a.value=="" then return b.value~="" end
            if b.value=="" then return false end
            return a.title:lower()<b.title:lower()
        end)
    end
    p.farbItems = items
    if not found then p.farbPath="" end
    p.farbCount = (#items-1) .. " LUTs"
end

function filter.sectionForFilterInDialog(f,p)
    scan(p)
    return {
        title="FarbLUT",
        f:row {
            f:push_button {title="Ordner wählen …",action=function()
                local paths=D.runOpenPanel {title="LUT-Ordner",canChooseDirectories=true,
                    canChooseFiles=false,allowsMultipleSelection=false,initialDirectory=prefs.root}
                if paths and paths[1] then prefs.root=paths[1] scan(p) end
            end},
            f:push_button {title="Aktualisieren",action=function() scan(p) end},
            f:static_text {title=bind("farbCount"),width_in_chars=12},
        },
        f:row {
            f:static_text {title="LUT"},
            f:popup_menu {items=bind("farbItems"),value=bind("farbPath"),width_in_chars=44},
        },
        f:row {
            f:static_text {title="Stärke"},
            f:slider {value=bind("farbStrength"),min=0,max=100,integral=true,width=180},
            f:edit_field {value=bind("farbStrength"),min=0,max=100,precision=0,width_in_chars=4},
            f:static_text {title="%"},
        },
        f:static_text {title="JPEG oder TIFF in sRGB · „Diesem Katalog hinzufügen“ deaktivieren."},
    }
end

local function process(p,path)
    local job=F.chooseUniqueFileName(P.child(P.getStandardFilePath("temp"),"FarbLUT-export-"..os.time()))
    F.createDirectory(job)
    assert(F.exists(job)=="directory","Kein temporärer Ordner verfügbar.")
    local ok,err=T.pcall(function()
        local strength=math.floor(tonumber(p.farbStrength or 100)+0.5)
        local quality=math.floor((tonumber(p.LR_jpeg_quality) or 0.92)*100+0.5)
        assert(strength>=0 and strength<=100,"Ungültige Stärke.")
        local file=assert(io.open(P.child(job,"filter.txt"),"wb"))
        file:write(path,"\n",p.farbPath,"\n",tostring(strength),"\n",tostring(quality),"\n")
        file:close()
        local exe=P.child(_PLUGIN.path,"FarbLUT.exe")
        local result=T.execute('""'..exe..'" "'..job..'" filter 1"')
        if result~=0 then
            local report=P.child(job,"error.txt")
            error(F.exists(report) and F.readFile(report) or "FarbLUT.exe konnte nicht ausgeführt werden.")
        end
    end)
    F.delete(job)
    if not ok then error(tostring(err)) end
end

function filter.postProcessRenderedPhotos(context,fc)
    local p=fc.propertyTable
    local invalid
    if not p.farbPath or F.exists(p.farbPath)~="file" then
        invalid="Bitte in FarbLUT eine verfügbare LUT wählen."
    elseif p.LR_format~="JPEG" and p.LR_format~="TIFF" then
        invalid="FarbLUT unterstützt im Lightroom-Export JPEG und TIFF."
    elseif p.LR_reimportExportedPhoto then
        invalid="Bitte „Diesem Katalog hinzufügen“ im Exportdialog deaktivieren."
    end
    if invalid then
        for _,target in ipairs(fc.renditionsToSatisfy) do target:renditionIsDone(false,invalid) end
        return
    end
    for source,target in fc:renditions() do
        local ok,problem=T.pcall(function()
            local success,path=source:waitForRender()
            if not success then error(tostring(path)) end
            if not source.wasSkipped then
                assert(path:lower()~=source.photo:getRawMetadata("path"):lower(),"Original geschützt.")
                process(p,path)
            end
        end)
        if ok then target:renditionIsDone(true) else target:renditionIsDone(false,tostring(problem)) end
    end
end
return filter