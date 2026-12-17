# Controller artwork attribution

The active Switch 2 Pro illustration is adapted from ControllerFaceView.cs in NS2ProCon by ErenYaeger999.

Source: https://github.com/ErenYaeger999/NS2ProCon/blob/main/src/NS2Pro.App/Controls/ControllerFaceView.cs
License: MIT. The full upstream notice is included as NS2ProCon-LICENSE.txt.

Adaptations: ported WinUI geometry and button positions to WPF DrawingContext; removed Nintendo logo assets and live-input dependencies; adjusted scaling, caption and rear-button layout. ControllerHub does not claim Nintendo endorsement. The illustration is a device depiction, not a verified dimensioned technical drawing.


NS2ProCon's MIT code license does not grant rights to third-party trademarks. No Nintendo or NS2ProCon app-logo asset is bundled.

## DualSense

White/black DualSense artwork by Al. Lopez, from Gamepad-Asset-Pack.
Repository: https://github.com/AL2009man/Gamepad-Asset-Pack
Pinned commit: a6d1113b0b3b2438bbbcb08a33f9a25eb2391d7c
Source: Controller Asset Pack/DualSense Controller Image/Default/Templates/White/DualSense Controller Layout (White-Black).png
SHA256: 1047c1d20888df9b85f8e5377558318b646d95671c1c09aa0dfe5574159013be
License: MIT; full notice in Gamepad-Asset-Pack-LICENSE.txt. Image unchanged; rendered with uniform scaling in WPF.
The author describes some pack assets as derived from official images and recommends this pack for personal/community use rather than commercially released games. Repository licensing does not grant PlayStation trademark rights or imply Sony endorsement.

## Controller layouts and local product previews

Xbox Series X Controller Overlay, Switch Pro Controller Overlay, DualShock 4 Controller V2 Model Overlay and Xbox One S Controller Overlay - White are unchanged PNGs from the same Gamepad-Asset-Pack commit above. They are the bundled layouts in Assets/Pads. The Xbox One S layout represents an unspecified standard gamepad. Edge and 8BitDo use family-level fallbacks when a local product photo is unavailable.

Local development builds can load optional images from artifacts/pad-photos. Those files are not part of the MIT asset pack and are excluded from publishing. They depict representative hardware, not the detected colour or exact SKU.
