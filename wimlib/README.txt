Bundled wimlib runtime
======================

WimSplitter bundles the official wimlib 1.14.5 Windows command-line binaries:

  x64\wimlib-imagex.exe and x64\libwim-15.dll
  x86\wimlib-imagex.exe and x86\libwim-15.dll

The matching upstream source release is included in source\wimlib-1.14.5.tar.gz.
License texts and the upstream Windows README are in licenses\.

Upstream:
  https://wimlib.net/
  https://wimlib.net/downloads/wimlib-1.14.5-windows-x86_64-bin.zip
  https://wimlib.net/downloads/wimlib-1.14.5-windows-i686-bin.zip
  https://wimlib.net/downloads/wimlib-1.14.5.tar.gz

wimlib-imagex is a separate process and is distributed under GPLv3-or-later.
The libwim library has the dual-license terms described in licenses\COPYING.txt.
The distribution also contains third-party license notices from the upstream
binary package. See the included license files for the complete terms.

Keep this entire wimlib\ directory next to the WimSplitter executable. The
application selects the x64 or x86 binary according to its process bitness.
