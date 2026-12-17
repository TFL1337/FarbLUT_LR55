return {
 LrSdkVersion = 5.0,
 LrSdkMinimumVersion = 5.0,
 LrToolkitIdentifier = "de.farblut.lr5.windows",
 LrPluginName = "FarbLUT",
 LrExportMenuItems = {
   { title = "FarbLUT – LUTs anwenden...", file = "Apply.lua" },
 },
 LrExportFilterProvider = {
   title = "FarbLUT", file = "Filter.lua", id = "FarbLUTFilter", supportsVideo = false,
 },
 VERSION = { major=2, minor=0, revision=0, build=1 },
}