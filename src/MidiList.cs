// Written by tools\midi-names.ps1. Change that instead of this.
// From the USB ID list, version 2026.12.25, kept by its volunteers at http://www.linux-usb.org/usb-ids.html under the 3-clause BSD license or the GPL.
namespace SampCheck
{
    static class MidiList
    {
        // A brand with its number, then its devices with theirs.
        public const string Text = @"
0499 Yamaha
 1000 UX256
 1001 MU1000
 1002 MU2000
 1003 MU500
 1004 UW500
 1005 MOTIF6
 1006 MOTIF7
 1007 MOTIF8
 1008 UX96
 1009 UX16
 100a EOS BX
 100c UC-MX
 100d UC-KX
 100e S08
 100f CLP-150
 1010 CLP-170
 1011 P-250
 1012 TYROS
 1013 PF-500
 1014 S90
 1015 MOTIF-R
 1016 MDP-5
 1017 CVP-204
 1018 CVP-206
 1019 CVP-208
 101a CVP-210
 101b PSR-1100
 101c PSR-2100
 101d CLP-175
 101e PSR-K1
 101f EZ-J24
 1020 EZ-250i
 1021 MOTIF ES 6
 1022 MOTIF ES 7
 1023 MOTIF ES 8
 1024 CVP-301
 1025 CVP-303
 1026 CVP-305
 1027 CVP-307
 1028 CVP-309
 1029 CVP-309GP
 102a PSR-1500
 102b PSR-3000
 102e ELS-01/01C
 1030 PSR-295/293
 1031 DGX-205/203
 1032 DGX-305
 1033 DGX-505
 1037 PSR-E403
 103c MOTIF-RACK ES
 1045 MM6
 1054 S90XS
 160f P-105
 1613 Clavinova CLP535
 1617 PSR-E353
 2000 DGP-7
 2001 DGP-5
 5000 CS1D
 5001 DSP1D
 5002 DME32
 5003 DM2000
 5004 02R96
 5005 ACU16-C
 5006 NHB32-C
 5007 DM1000
 5008 01V96
 5009 SPX2000
 500a PM5D
 500b DME64N
 500c DME24N
 7000 DTX
 7010 UB99
0582 Roland
 0000 UA-100
 0002 UM-4/MPU-64
 0003 SoundCanvas SC-8850
 0004 U-8
 0005 UM-2
 0007 SoundCanvas SC-8820
 0008 PC-300
 0009 UM-1
 000b SK-500
 000c SC-D70
 0010 EDIROL UA-5
 0011 Edirol UA-5 Sound Capture
 0012 XV-5050
 0013 XV-5050
 0014 EDIROL UM-880
 0015 EDIROL UM-880
 0016 EDIROL SD-90
 0017 EDIROL SD-90
 0018 UA-1A
 001b MMP-2
 001c MMP-2
 001d V-SYNTH
 001e V-SYNTH
 0023 EDIROL UM-550
 0024 EDIROL UM-550
 0025 EDIROL UA-20
 0026 EDIROL UA-20
 0027 EDIROL SD-20
 0028 EDIROL SD-20
 0029 EDIROL SD-80
 002a EDIROL SD-80
 002b EDIROL UA-700
 002c EDIROL UA-700
 002d XV-2020
 002e XV-2020
 002f VariOS
 0030 VariOS
 0033 EDIROL PCR
 0034 EDIROL PCR
 0035 M-1000
 003b BOSS GS-10
 003c BOSS GS-10
 0040 GI-20
 0041 GI-20
 0042 RS-70
 0043 RS-70
 0044 EDIROL UA-1000
 0047 EDIROL UR-80
 0048 EDIROL UR-80
 0049 EDIROL UR-80
 004a EDIROL UR-80
 004b EDIROL M-100FX
 004c EDIROL PCR-A
 004d EDIROL PCR-A
 004e EDIROL PCR-A
 004f EDIROL PCR-A
 0050 EDIROL UA-3FX
 0052 EDIROL UM-1SX
 0060 EXR Series
 0064 EDIROL PCR-1
 0065 EDIROL PCR-1
 0066 EDIROL PCR-1
 0067 EDIROL PCR-1
 006a SP-606
 006b SP-606
 006d FANTOM-X
 006e FANTOM-X
 0073 EDIROL UA-25
 0074 EDIROL UA-25
 0075 BOSS DR-880
 0076 BOSS DR-880
 007a RD
 007b RD
 007d EDIROL UA-101
 0080 G-70
 0081 G-70
 0084 V-SYNTH XT
 0089 BOSS GT-PRO
 008b EDIROL PC-50
 008c EDIROL PC-50
 008d EDIROL UA-101 USB1
 0092 EDIROL PC-80
 0093 EDIROL PC-80
 0096 EDIROL UA-1EX
 009a EDIROL UM-3EX
 009d EDIROL UM-1
 00a0 MD-P1
 00a3 EDIROL UA-4FX
 00a6 Juno-G
 00a9 MC-808
 00ad SH-201
 00b2 VG-99
 00b3 VG-99
 00b7 BK-7m/VIMA JM-5/8
 00c2 SonicCell
 00c4 EDIROL M-16DX
 00c5 SP-555
 00c7 V-Synth GT
 00d1 Music Atelier
 00d3 M-380/400
 00da BOSS GT-10
 00db BOSS GT-10 Guitar Effects Processor
 00dc BOSS GT-10B
 00de Fantom G
 00e6 EDIROL UA-25EX
 00e7 EDIROL UA-25EX
 00e9 UA-1G
 00eb VS-100
 00f6 GW-8/AX-Synth
 00f8 JUNO Series
 00fc VS-700C
 00fd VS-700
 00fe VS-700 M1
 00ff VS-700 M2
 0100 VS-700
 0101 VS-700 M2
 0102 VB-99
 0104 UM-1G
 0106 UM-2G
 0108 UM-3G
 0109 eBand JS-8
 010d A-500S
 010f A-PRO
 0110 A-PRO
 0111 GAIA SH-01
 0113 ME-25
 0114 SD-50
 0116 WAVE/MP3 RECORDER R-05
 0117 VS-20
 0119 OCTAPAD SPD-30
 011c Lucina AX-09
 011e BR-800
 0120 OCTA-CAPTURE
 0121 OCTA-CAPTURE
 0123 JUNO-Gi
 0124 M-300
 0127 GR-55
 012a UM-ONE
 012b DUO-CAPTURE
 012f QUAD-CAPTURE
 0130 MICRO BR BR-80
 0132 TRI-CAPTURE
 0134 V-Mixer
 0138 Boss RC-300
 0139 Boss RC-300
 013a JUPITER-80
 013e R-26
 0145 SPD-SX
 014b eBand JS-10
 014d GT-100
 0150 TD-15
 0151 TD-11
 0154 JUPITER-50
 0156 A-Series
 0158 TD-30
 0159 DUO-CAPTURE EX
 015b INTEGRA-7
 015d R-88
 01b5 Boutique Series
 01b6 Boutique Series
 01cd Boutique TB-03
 01cf Boutique TR-09
 01df Rubix22
 01e0 Rubix24
 01e1 Rubix44
 01ef Go:KEYS
 01fd Boutique SH-01A
 01ff Boutique D-05
 020a TR-8S
 025c Boutique TR-06
 028c Boutique JD-08
 028e Boutique JX-08
 0505 EDIROL UA-101
0763 M-Audio
 0115 KeyRig 25
 0117 Trigger Finger
 0119 MidAir
 0150 Uno
 0160 1x1
 0192 Keystation 88es
 0193 ProKeys 88
 0194 ProKeys 88sx
 0195 Oxygen 8 v2
 0196 Oxygen 49
 0197 Oxygen 61
 0198 Axiom 25
 0199 Axiom 49
 019a Axiom 61
 019b KeyRig 49
 019c KeyStudio
 1001 MidiSport 2x2
 1002 MidiSport 2x2
 1003 MidiSport 2x2
 1010 MidiSport 1x1
 1011 MidiSport 1x1
 1015 Keystation
 1020 Midisport 4x4
 1021 MidiSport 4x4
 1030 MIDISPORT 8x8
 1033 MidiSport 8x8/s
 1041 MidiSport 2x4
 1110 MidiSport 1x1
 2001 Quattro
 2002 Duo
 2003 AudioPhile
 2004 MobilePre
 2006 Transit
 2007 Sonica Theater
 2008 Ozone
 200d OmniStudio
 200f MobilePre
 2010 Fast Track
 2012 Fast Track Pro
 2013 JamLab
 2019 Ozone Academic
 201a Micro
 201d Producer
 2024 Fast Track MKII
 202e Axiom 61
 2080 Fast Track Ultra
07cf Casio
 6801 PL-40R
 6803 CTK-3500
07fd MOTU
 0000 FastLane
 0002 Audio for 64 bit
 0004 Microbook I/II/IIc
 0008 M Series
 000b M Series
08e4 Pioneer
 0184 DDJ-WeGO
 0185 DDJ-WeGO2
0944 Korg
 0001 PXR4 4-Track Digital Recorder
 0020 KAOSS Pad KP3 Dynamic Effect/Sampler
 0023 KAOSSILATOR PRO Dynamic Phrase
 010d nanoKEY
 010e nanoPAD
 010f nanoKONTROL
 0117 nanoKONTROL2
 012f SQ-1
 0154 NTS-1 digital kit mkII
 0203 KRONOS
 0f03 K-Series K61P
09e8 Akai
 0029 APC40 mkII
 0045 MPK Mini Mk II
 0062 MPD16
 006d EWI electronic wind instrument
 0071 MPK25
 0076 LPK25
 007c MPK Mini
0a3f Swissonic
0a4d Evolution
 0064 MK-225
 0065 MK-225C
 0066 MK-225C
 0067 MK-425C
 0078 MK-37
 0079 MK-37C
 007a MK-37C
 008c TerraTec MIDI MASTER
 008d MK-249C
 008e MK-249C
 008f MK-449C
 0090 Keystation 49e
 0091 Keystation 61es
 00a0 MK-361
 00a1 MK-361C
 00a2 MK-361C
 00a3 MK-461C
 00b5 Keystation Pro 88
 00d2 E-Keys
 00f0 UC-16
 00f1 X-Session
 00f5 UC-33e
0a73 Mackie
 0002 XD-2
0a92 ESI
 0011 SYS WaveTerminal U2A
 0021 GIGAPort
 0031 GIGAPortAG
 0053 AudioTrak Optoplay
 0061 Waveterminal U24
 0071 MAYA EX7
 0091 Maya 44
 00b1 MAYA EX5
 1000 MIDI Mate
 1010 RoMI/O
 1020 M4U
 1030 M8U
 1090 KeyControl49
 10a0 KeyControl25
0e41 Line 6
 4147 TonePort GX
 414d Pod HD500
 4156 POD HD Desktop
 4250 BassPODxt
 4252 BassPODxt Pro
 4642 BassPODxt Live
 4650 PODxt Live
 4750 GuitarPort
 5044 PODxt
 5050 PODxt Pro
 534d SeaMonkey
0f54 Kawai
 0101 MP6 Stage Piano
0ffc Nord
 0021 Stage 2
 002a Piano 4
1235 ?
 0001 Novation|ReMOTE Audio/XStation First Edition
 0002 Novation|Speedio
 0003 Novation|RemoteSL + ZeroSL
 0004 Novation|ReMOTE LE
 0005 Novation|XIOSynth
 0006 Novation|XStation
 0007 Novation|XIOSynth
 0008 Novation|ReMOTE SL Compact
 0009 Novation|nIO
 000a Novation|Nocturn
 000b Novation|ReMOTE SL MkII
 000c Novation|ZeRO MkII
 000e Novation|Launchpad
 0010 Focusrite|Saffire 6
 0011 Novation|Ultranova
 0012 Novation|Nocturn Keyboard
 0013 Focusrite|VRM Box
 0014 Focusrite|VRM Box Audio Class
 0015 Novation|Dicer
 0016 Novation|Ultranova
 0018 Novation|Twitch
 0019 Novation|Impulse 25
 001a Novation|Impulse 49
 001b Novation|Impulse 61
 0032 Novation|Launchkey 61
 0069 Novation|Launchpad MK2
 0102 Novation|LaunchKey Mini MK3
 4661 Novation|ReMOTE25
 8000 Focusrite|Scarlett 18i6
 8002 Focusrite|Scarlett 8i6
 8006 Focusrite|Scarlett 2i2
 8008 Focusrite|Saffire 6
 800a Focusrite|Scarlett 2i4
 800c Focusrite|Scarlett 18i20
 800e Focusrite|iTrack Solo
 8010 Focusrite|Forte
 8012 Focusrite|Scarlett 6i6
 8014 Focusrite|Scarlett 18i8
 8016 Focusrite|Scarlett 2i2
 8202 Focusrite|Scarlett 2i2 2nd Gen
 8203 Focusrite|Scarlett 6i6
 8204 Focusrite|Scarlett 18i8 2nd Gen
 8210 Focusrite|Scarlett 2i2 3rd Gen
 8211 Focusrite|Scarlett Solo
 8214 Focusrite|Scarlett 18i8 3rd Gen
 8215 Focusrite|Scarlett 18i20 3rd Gen
12e6 Waldorf
 0013 Blofeld
1397 Behringer
 0004 FCA1616
 00bc BCF2000
13b2 Alesis
 0030 Multimix 8
15e4 Numark
 0024 Mixtrack
 003c DJ2GO2 Touch
170b Swissonic
 0011 MIDI-USB 1x1
17a0 Samson
17cc Native Instruments
 041c Audio 2 DJ
 041d Traktor Audio 2
 0808 Maschine
 0815 Audio Kontrol 1
 0839 Audio 4 DJ
 0d8d Guitarrig Mobile
 1001 Komplete Audio 6
 1110 Maschine Mikro
 1915 Session I/O
 1940 RigKontrol3
 1969 RigKontrol2
 1978 Audio 8 DJ
 2305 Traktor Kontrol X1
 4711 Kore
 4712 Kore Controller 2
 baff Traktor Kontrol S4
1935 Elektron
 000d Digitakt
194f PreSonus
 0101 AudioBox 22 VSL
 0102 AudioBox 44 VSL
 0103 AudioBox 1818 VSL
 0201 FaderPort
 0301 AudioBox
1acc Midiplus
 0103 AudioLink plus 4x4 2.9.28
1c75 Arturia
 0288 KeyStep
1d03 iCON
 0028 iCreativ
2367 Teenage Engineering
 0002 OP-1 Portable
 000c OP-Z Portable
2573 ESI
 0017 MAYA22
2662 Moog
2af4 ROLI
 0100 Seaboard GRAND
 0200 Seaboard RISE
 0300 BlueWing Proto
 0400 VOICE
 0500 BLOCKS
4752 Miditech
 0011 Midistart-2
7104 CME
 2202 UF5/UF6/UF7/UF8 MIDI Master Keyboard
9516 Studiologic
";
    }
}
