# Third-party notices

## rivalcfg

The TrueMove Air DPI lookup table in `AeroxProtocol.cs` is a flattened copy of the `choices` values in [rivalcfg's `truemove_air.py`](https://github.com/flozz/rivalcfg/blob/189ff05f4022d58b9bac5cf388ad4a4b4892fc7f/rivalcfg/devices/dpi/truemove_air.py), by the rivalcfg contributors. The upstream project distributes it under the **Do What The Fuck You Want To Public License, Version 2** (WTFPL-2.0). The table is included under those upstream terms; the project-wide Apache-2.0 license does not replace them.

The upstream license text follows:

            DO WHAT THE FUCK YOU WANT TO PUBLIC LICENSE
                    Version 2, December 2004

 Copyright (C) 2004 Sam Hocevar <sam@hocevar.net>

 Everyone is permitted to copy and distribute verbatim or modified
 copies of this license document, and changing it is allowed as long
 as the name is changed.

            DO WHAT THE FUCK YOU WANT TO PUBLIC LICENSE
   TERMS AND CONDITIONS FOR COPYING, DISTRIBUTION AND MODIFICATION

  0. You just DO WHAT THE FUCK YOU WANT TO.


## alloyctl

[alloyctl's Aerox 3 Wireless protocol documentation](https://github.com/szymonwilczek/alloyctl/blob/245049733867834bbd565bc69e7219c369061d70/Documentation/protocol/steelseries-aerox3-wireless.rst) and associated driver were consulted for device identifiers, packet formats, and observed behavior. alloyctl is licensed under GPL-2.0-only. Those references are cited as sources of protocol information; the C# transport and packet-handling implementation in this repository is not presented as a copy or port of alloyctl code. A review of the current source did not identify verbatim alloyctl implementation code; that review is not a legal determination. The shared DPI values are attributed above to their actual copied source, rivalcfg.
