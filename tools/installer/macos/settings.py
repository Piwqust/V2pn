# How the Mac disk image opens in Finder: read by dmgbuild (tools/package-macos.sh), not run by itself.
#   dmgbuild -s settings.py -D here=<this folder> -D app=<V2pn.app> V2pn <output.dmg>
# The places of the icons are in layout.json; art.py draws the background around the same places.
import json
import os

here = defines['here']  # noqa: F821  (dmgbuild gives "defines")
layout = json.load(open(os.path.join(here, 'layout.json'), encoding='utf-8'))
app = defines['app']  # noqa: F821

files = [(app, 'V2pn.app')]
symlinks = {'Applications': '/Applications'}
hide_extensions = ['V2pn.app']
icon_locations = {'V2pn.app': tuple(layout['app']), 'Applications': tuple(layout['folder']),
                  # A Finder set to show hidden files shows these two as well: below the picture, out of the way.
                  '.background.tiff': (layout['app'][0], 900), '.VolumeIcon.icns': (layout['folder'][0], 900)}

# LZMA: opens on macOS 10.15 and later (V2pn needs 13.6), about a sixth smaller to download than zlib.
format = defines.get('format', 'ULMO')  # noqa: F821
filesystem = 'HFS+'
icon = os.path.join(here, 'disk.icns')
# With background@2x.png beside it, dmgbuild joins the two into one picture for both kinds of screens.
background = os.path.join(here, 'background.png')

default_view = 'icon-view'
icon_size = layout['icon']
text_size = layout['text']
label_pos = 'bottom'
arrange_by = None
show_icon_preview = False
show_item_info = False
show_status_bar = show_tab_view = show_toolbar = show_pathbar = show_sidebar = False
# Finder counts the title bar in, and the place from the screen's lower left corner.
window_rect = ((396, 250), (layout['width'], layout['height'] + layout['title_bar']))
