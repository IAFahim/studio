# Publishing a demo card

Each installed package describes its samples in `studio-demos.json` next to `package.json`. The project root uses the same format for the showcase and scenes built outside samples. The standalone Needle project supplies its package manifest directly. The browser reads these files when you open it or choose **Refresh**.

## Make a recording

1. Build scenes with `./s d`. Close the Editor for that checkout. Run `STUDIO_PREVIEW_ONLY='tl.unity.ui - Menu' ./s p` on a graphics machine. On a headless Linux runner use `STUDIO_PREVIEW_ONLY='tl.unity.ui - Menu' xvfb-run -a ./s p`.
2. Inspect the JPG and PNG under `Logs/previews`. Use [the shot list](../../eng/preview-shots.json) to retime the input or tighten the crop. Check the first and last frames, the cause and effect, and small labels. Discard failed takes.
3. Give the files new versioned names such as `menu-v2.jpg` and `menu-v2.png`. Upload them with `gh release upload media menu-v2.jpg menu-v2.png --repo IAFahim/tl.unity.ui` from their local folder. Use the owning repository. If this is its first media release, create a dedicated pre-release with `gh release create media --prerelease --latest=false --title "Studio demo media" --notes "Silent previews and stills" --repo IAFahim/tl.unity.ui`.
4. Update that package's manifest URLs and captions. Check the card at its actual size, switch between media, scroll away and return. Reopen the window offline to verify the cached copy. Commit the manifest and its Editor-generated metadata. Keep all preview files out of git.

## Manifest fields

The file has one `demos` array. Give each playable scene its own entry. Two scenes from one sample share `sample` and have different `scene` values.

| Field | How Studio uses it |
|---|---|
| `sample` | Exact Package Manager sample display name. Use the card title for a host-built demo. |
| `scene` | Exact scene filename without the `.unity` extension. Keep SubScenes out of the list. |
| `shows`, `changes`, `tryIt` | Three short sentences. Name the visible action, what the library changes and the control to try after Play. |
| `media` | Array of objects with `kind`, `url` and optional `title`. Use a direct HTTPS GitHub Release asset URL. The first video plays first, followed by the rest in their original order. |
| `kind` | `video` uses a JPG or PNG sheet of 40 frames in five columns and eight rows, each 400 × 224, read left to right from the top. `image` is a PNG or JPG still. |
| `seconds` | Playback length of one loop, up to ten seconds. Defaults to four. The recorder samples the whole shot into 40 frames. |
| `captions` | Two to four objects per video with `start`, `end` and `text`. Times use playback seconds. A line appears at its start and disappears at its end. Set `captionAtTop` on the video when the important controls sit at the bottom. |

Each URL identifies one immutable cache entry. A replacement take needs a new URL. Each asset is limited to 8 MiB, 4096 pixels on either axis and 8,847,360 pixels total. Delete `Library/Studio/Previews` with the Editor closed to clear the local cache.

To compare two values in a single loop, record the same shot twice. For example, open Force Demo, select **Push**, and capture one pass at Strength 4 and one at Strength 8. Keep 20 evenly spaced frames per pass, including both endpoints. Put the first pass in the top four rows and the second in the bottom four. Set `seconds` to the combined duration and start the second caption halfway through. Add the two endpoint stills as `image` items if the final positions are worth inspecting separately.

The [designer guide](../designer-guide.md) covers the settings you can change in the scenes.
