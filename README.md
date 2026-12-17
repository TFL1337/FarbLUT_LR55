# FarbLUT 2.0

**LUT support for Adobe Photoshop Lightroom 5.5 on Windows x64**

FarbLUT lets you apply supported look-up tables (LUTs) to selected Lightroom photos or use a LUT as a post-processing action during export. Image processing runs locally.

> **Testing status:** Lua syntax, color-profile-aware test image processing, a 300-dpi portrait preview, subfolder discovery, resized-window layout, and communication between the Lua filter and the EXE using a simulated Lightroom interface have been tested. A complete end-to-end run in the Lightroom UI has **not yet been performed**.

## Requirements

- Adobe Photoshop Lightroom 5.5
- Windows x64
- Microsoft .NET Framework 4.x with WPF for the executable launched by Lightroom

The source code is included in the package.

## Installation and updating

1. Extract the ZIP archive completely.
2. If version 1 is already installed, close Lightroom.
3. Replace the existing `FarbLUT.lrplugin` folder with the folder of the same name from this package.
4. Keep your own LUT files **outside** the plugin directory so they are not lost when updating.
5. Restart Lightroom and check the version in **File > Plug-in Manager**.
6. If the plugin location has changed, remove the old entry and select **File > Plug-in Manager > Add** to add the new `FarbLUT.lrplugin` folder.

## Apply LUTs and create catalog copies

1. Select one or more photos in Lightroom's filmstrip. Open **File > Plug-in Extras > FarbLUT – Apply LUTs…**.
2. When first launched, choose a LUT folder after the preview has been rendered. Lightroom remembers your choice even if you cancel the FarbLUT window. Use **Choose Folder** to change it or **Refresh** to rescan files. Relative paths distinguish files with identical names in different subfolders. Inaccessible folders or directory links may be skipped. If your LUTs are in cloud storage, make sure they are available locally.
3. Click a LUT once to preview it at 100% and show it alongside the lower list. Double-click it or choose **Add LUT** to add it to the output stack. **Only LUTs in the lower list are applied**, from top to bottom. For example, try `01 Abendlicht` at 65%, followed by `02 Matte Schatten` at 40%, from the `Beispiel-LUTs` folder.
4. Select an added LUT in the lower list to adjust its strength, reorder it, or remove it. **Show Before** displays the original appearance with the existing Lightroom adjustments. The window can be maximized. The preview uses a reduced-size JPEG of the active photo only.
5. Choose the output format in the bottom-left corner: **16-bit-per-channel TIFF or PNG**, or **8-bit JPEG**. JPEG quality is adjustable from 0 to 100%; the default is 92%. A setting of 0 uses the encoder's lowest quality level (1). Click **Apply to …** to process every selected photo at full resolution as an sRGB copy.
6. New copies are saved beside the originals with suffixes such as `-LUT.tif`, `-LUT.png`, or `-LUT.jpg`. Existing files are preserved; a number is appended if a filename conflicts. If collection settings or filters hide a new copy, open the original image folder in Lightroom's Library module.

### Important notes about copies

- LUT adjustments are baked into the exported pixels. Start again from the original to create a different combination.
- The original photo and its develop settings remain unchanged.
- Created copies include a color profile, but **EXIF and IPTC metadata are not carried over**.
- An uncompressed 24 MP TIFF requires approximately **144 MB**. Even JPEG and PNG processing temporarily requires space for a TIFF.
- Cancellation takes effect **between photos**; copies already imported are retained.

## Lightroom export without an additional catalog copy

1. Open **File > Export** and select **Hard Drive** as the destination.
2. In the left pane, under **Post-Process Actions**, select **FarbLUT** and enable it by double-clicking or choosing **Insert**. Scroll to the **FarbLUT** settings on the right. These are independent of Lightroom's **After Export** setting.
3. Choose a LUT from your saved folder or one of its subfolders. Set the strength from **0 to 100%**. The folder can also be changed and its contents refreshed here. Both dialogs share the same folder selection.
4. Choose **JPEG or TIFF** in Lightroom's File Settings. Use **sRGB** for the supplied LUTs. Make sure **Add to This Catalog** is disabled, then click **Export**. To disable FarbLUT processing, remove the post-process action.

### Export behavior and limitations

- The action modifies Lightroom's rendered export file once; it does **not** create an additional catalog copy.
- At **0% strength**, the export remains unchanged.
- PNG output is available in the separate FarbLUT window, not through this export action.
- JPEG exports are recompressed using the selected quality, so file-size limits may be exceeded.
- TIFF files are written uncompressed.
- The filter passes existing metadata and the color profile to the encoder, although individual metadata fields may change.
- The LUT also affects watermarks.
- If the filter fails, Lightroom's exported file **without the LUT** may remain in the destination folder. Check error messages before distributing files.

## Supported LUT formats

| Format | Support |
| --- | --- |
| CUBE text files | `LUT_3D_SIZE` from 2 to 129, with trilinear interpolation; or `LUT_1D_SIZE`. Extensions: `.cube` or `.lut`. |
| Discreet text files | A `LUT:` header and one or three integer tables; for example, `LUT: 3 1024 1024`. |

**Not supported:** combined 1D/3D tables in a single file, proprietary binary formats, and other `.lut` variants.

**Color space note:** FarbLUT does not automatically convert camera Log footage or images to sRGB or Rec. 709.

## Testing

The following have been checked:

- Lua syntax
- Processing test images containing color profiles
- Previewing a 300-dpi portrait image
- Searching LUT subfolders
- Layout behavior when the window is enlarged
- Passing data from the Lua filter to the EXE using a simulated Lightroom API

A full Lightroom UI integration test is still outstanding.

---

**Note:** Interface labels above are English translations of labels in the original German instructions. The labels shown by your Lightroom installation or FarbLUT build may differ.
