// How standing heaters draw the pipes between them (Torchship/Torch/PipeModel.cs), on the mod's own pictures: whole layouts, put
// together from each heater's picture and compared with what the artist's own script makes of them. Its answers were worked out
// there and written down here. Part of TorchTests.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Torchship;

internal static partial class TorchTests
{
    // Heaters: b barrel, m module, k kiln, o Orochi, c Compressore, with the column and row of its top left tile and its quarter turns, all seen with
    // the heaters upright or upside down | MD5 of the colours, 26 by 24 tiles | of the normals | one pixel: its place, its colour, its normal
    private static readonly string[] Layouts =
    {
        "k4,0,3 c3,6,1 c5,6,1 m1,10,1 c0,13,1 c18,5,3 c20,5,3 c22,5,3 c19,7,1 c21,7,1|e2588a4ef0ff4d0b6f74ac612200cc33|da8e19bc4ba5ecc5cfae30399e0e889c|87,32=80,80,76,91,201,224",
        "k3,0,3 c2,3,1 c4,3,1 k6,3,1 m4,6,3 c5,6,3 m7,6,3 k8,6,3 o12,6,3 o0,10,3 b3,10,3 k2,14,1 k4,14,1 c7,14,1 o9,14,1|03635f19a791d49db65b742225c7c7c5|5d0a447e94e31861128477ac1376e047|206,118=56,50,48,112,127,254",
        "o1,0,3 c4,0,3 c6,0,3 m3,3,1 k4,3,1 b6,3,1 b7,3,1 b8,3,1 k2,6,3 c4,6,3 k7,6,3 k9,6,3 m1,9,1 c2,9,1 m0,12,3 k1,12,3 o3,12,3 b6,12,3 m1,15,1 c3,15,1 b5,15,1 c18,6,3 c20,6,3 c18,8,1 c20,8,1|a4cc882fe83b6e73f28f1d9e861157ad|3a5d5f3a1693367b4db94c8fd943e419|24,24=0,0,0,127,127,255",
        "b1,0,2 c3,3,2 m5,3,2 b6,3,2 b7,3,2 o8,3,2 b3,6,0 m6,6,0 b7,6,0 k8,6,0 b12,6,0 m0,9,2 c0,12,0 k2,12,0 b4,12,0|8a8799afc10ec8ee5ce8d9bb3456ac2e|a149cf89aa5c2f1809e127bd79ea8066|124,53=35,35,35,214,128,186",
        "b0,0,3 c1,0,3 m3,0,3 o3,3,1 k6,3,1 o10,3,1 b4,6,3 o2,13,1 m5,13,1 o6,13,1|393e57aa56a44f99f399defe37fd9ebf|1f0a82da0845c125d5b49faff4679f98|85,243=70,70,67,56,127,233",
        "b4,4,1 c5,4,1 m7,4,1 b3,10,1 o0,13,3 c3,13,3 b5,13,3 b6,13,3 c7,13,3 b4,16,1|dd0be891f3b9defee09fb70785467862|e4e316eab79d35dd0da8b18e3c331548|27,247=103,103,98,132,127,254",
        "k3,0,1 c5,0,1 m3,4,3 m4,4,3 m5,4,3 c8,4,3 m10,4,3 c1,7,1 c3,7,1 o5,7,1 m8,7,1 m3,10,3 m2,13,1 c3,13,1 o5,13,1|bbd6f54c8d47b6c5dc82f9594931ecd4|0f6eb86053dce7c26a07be8583875ca6|49,23=46,37,33,64,129,238",
        "b1,0,3 k1,3,1 b2,6,3 c2,15,1 b4,15,1 o7,15,1 c18,4,3 c20,4,3 c23,4,3 c18,6,1 c20,6,1 c22,6,1|c4bdc2ea648f9bd955bbce2e70598b16|cc082a1e4323944ca5e20136d4b56756|381,82=19,88,63,165,58,228",
        "c2,0,2 o4,0,2 k7,0,2 m9,0,2 b12,0,2 c4,4,0 o6,4,0 b9,4,0 o2,8,2 b6,8,2 c1,11,0 o3,11,0 k6,11,0 m8,11,0 b9,11,0 o1,14,2 m4,14,2 o5,14,2 c8,14,2 b2,17,0 o3,17,0 c18,4,2 c20,4,2 c22,4,2 c19,6,0 c22,6,0|c599c705a857fd0f785190cf7b89e13a|736d1ed76448a04ba290781b294ec614|107,39=61,61,59,127,207,181",
        "m1,0,3 m2,0,3 b4,0,3 o1,3,1 b1,6,3 k2,6,3 m4,6,3 b6,6,3 m3,12,3 b4,12,3 m5,12,3 b6,12,3 m7,12,3 c19,6,3 c21,6,3 c17,8,1 c19,8,1 c21,8,1|5f3023defaaf1cfe6abe34e866fcf935|7e955ce2dd56556eb89063fdd968ed73|57,218=192,163,73,159,159,247",
        "k0,0,2 m3,3,0 m5,3,0 b6,3,0 o8,3,0 k3,6,2 m5,6,2 o6,6,2 m3,9,2 c19,6,2 c21,6,2 c18,8,0 c20,8,0|730bfe7576d5ff39c9fe3521d2902d2c|6342c6a8ae331b973889fd908dd53d06|123,121=93,84,83,127,127,255",
        "b2,0,0 b5,0,0 b1,6,0 c2,6,0 o4,6,0 k7,6,0 o4,9,2 m9,9,2 c10,9,2 c12,9,2 m14,9,2 m4,12,0 o5,12,0 c17,6,2 c19,6,2 c21,6,2 c18,8,0 c21,8,0|1960609c87903d8bbe252499f3f58a15|c12153cac0e6c986cc9fdd723b7ee5b0|362,155=82,82,82,165,202,223",
        "m0,0,2 c1,0,2 k3,3,0 b5,3,0 k7,3,0 o9,3,0 m13,3,0 b1,6,2 m4,6,2 c5,6,2 c7,6,2 k0,12,2 c19,6,2 c22,6,2 c24,6,2 c19,8,0 c21,8,0|ded72fb10521a2d566fcff7fe3e17c6a|7ab5b88d5122585c9585c264787e2cf8|86,88=91,91,86,120,123,254",
        "o4,0,3 o7,0,3 k10,0,3 b2,3,3 m3,3,3 k4,3,3 m2,6,3 k4,9,1 o6,9,1 o9,9,1 b0,12,3 c2,15,1 b6,15,1 k8,15,1 k10,15,1|be733631f54b62916b32bc8fabf65991|ecd6f773f945e462f7e8b1a325aee615|181,32=80,80,76,127,201,231",
        "o2,0,2 o6,0,2 o9,0,2 k1,3,0 c3,3,0 k5,3,0 k3,6,2 m5,6,2 c0,9,0 k1,15,0 c3,15,0 m6,15,0|91f53deb89fe469242ce844b9ffaf480|102215b5b05ccd87500db97475561507|70,280=80,80,76,127,127,255",
        "k0,0,3 o2,0,3 b5,0,3 m1,3,1 c2,3,1 c4,3,1 m7,3,1 c3,6,1 k5,6,1 k7,6,1 o2,9,3 o5,9,3 c8,9,3 m3,12,1 b4,12,1 o5,12,1 c17,5,3 c19,5,3 c21,5,3 c18,7,1|144fdec47a19b9b50b54953287f118bb|89bf95dd1d1c220bced5ac362fc7e6ce|347,94=123,121,125,167,159,244",
        "b4,0,0 o7,0,0 b1,4,2 b2,4,2 k3,4,2 o5,4,2 o8,4,2 o1,7,0 o1,10,2 m4,10,2 m5,10,2 m6,10,2 c8,10,2 m3,13,0 b4,13,0 k6,13,0|23d0f1ad5f224c3a044b13d0ad6a427d|099eb69a6045f7e98178dd67b01644e7|144,85=163,139,80,76,127,244",
        "o2,0,3 b4,3,1 o5,3,1 c10,3,1 c3,6,1 c5,6,1 m7,6,1 m8,6,1 b1,10,3 m3,13,1 m5,13,1 c6,13,1 b8,13,1 c19,4,3 c19,6,1 c21,6,1 c23,6,1|db575b1989ed09bd091068f56570b197|1b2fc2cba902f4f788fcc375e7bb38e4|311,116=101,103,107,127,102,253",
        "m2,0,2 k4,0,2 k2,3,0 k4,3,0 c6,3,0 b4,10,2 o5,10,2 m2,13,0 b5,13,0 c6,13,0 k8,13,0 c18,5,2 c19,7,0 c21,7,0 c23,7,0|5a4907a169b78d86fecf233da88689db|9e87faeeaedb6da1125960ec4e203056|93,173=35,35,35,75,80,234",
        "m4,3,0 k5,3,0 m7,3,0 b2,6,2 o3,6,2 m6,6,2 k4,9,0 b6,9,0 b9,9,0 o10,9,0 k13,9,0 o1,12,2 c4,12,2 c7,12,2 m9,12,2 k10,12,2 c18,2,2 c21,2,2 c23,2,2 c18,4,0 c20,4,0|d4430c062183f24b7f2209495a415222|49aed04322d63392811e26f5206c2fca|45,138=91,91,86,127,122,254",
        "m3,0,3 m4,0,3 o0,3,1 m3,3,1 o4,3,1 m7,3,1 k2,6,3 b4,6,3 c3,9,1 k1,12,1 c3,12,1 c5,12,1 o9,12,1 c12,12,1 c19,2,3 c21,2,3 c19,4,1 c21,4,1|890123037bc769844d4d352d1ee783cb|e049f105af72ec466eb251d8bb2d190e|177,227=35,35,35,174,179,234",
        "m3,0,3 k4,0,3 c3,3,1 k7,3,1 m9,3,1 c10,3,1 c12,3,1 o2,10,1 m5,10,1 c6,10,1 o2,14,1 o7,14,1 c12,14,1 b14,14,1 c19,4,3 c19,6,1 c21,6,1 c23,6,1|d1af5918af1c0793ffe94808dbd8403c|aa6bd1cbee8fc6f02f93193f803df305|184,74=34,33,31,165,113,248",
        "b0,0,2 c1,3,2 m3,3,2 k2,6,0 m4,6,0 o5,6,0 k8,6,0 m10,6,0 k4,9,2 c3,12,0 o5,12,0 c8,12,0 b10,12,0|4a20af041e458d0c0f417cf4264b4671|533a72eb54617c52540f57986cd12daf|88,101=91,91,86,127,132,254",
        "k1,0,2 m3,0,2 b5,0,2 m6,0,2 c9,0,2 o4,9,0 k7,9,0 b10,9,0 k2,12,2 b4,12,2 o6,12,2 k11,12,2 b3,15,0 c17,3,2 c19,3,2 c19,5,0 c21,5,0 c23,5,0|c9b5fc32222fda568c276e8b45bc2dbc|a4eedd4beacce1021e0a48b0ff455cb9|56,204=112,114,119,135,127,255",
        "c1,0,3 m3,0,3 k4,0,3 c3,3,1 o6,3,1 c9,3,1 c13,3,1 m0,6,3 b1,6,3 c4,6,3 o2,12,3 m5,12,3 b3,15,1 m5,15,1 c8,15,1 m10,15,1 c13,15,1 c19,2,3 c21,2,3 c19,4,1 c21,4,1|dea44c64044bcb6f892096eb4740e57f|ea0d77ef1f063902353a3899f907d50e|338,74=70,70,67,127,207,181",
        "k0,0,0 o2,0,0 o2,4,2 m5,4,2 m6,4,2 c7,4,2 m9,4,2 k4,7,0 c6,7,0 o8,7,0 o3,10,0 m6,10,0 o0,13,0 c3,13,0 c5,13,0 b7,13,0 c19,5,2 c17,7,0 c19,7,0|c9f4d47ecfb8cb4d8d2591f27e441198|fc805e763686c810a9422b061c0cbb0f|50,36=128,117,107,94,188,234",
        "m2,0,0 m3,0,0 o6,0,0 c9,0,0 c2,3,0 k4,3,0 m1,7,2 k2,7,2 c4,10,0 m2,13,2 m2,16,0 m3,16,0 c17,2,2 c19,2,2 c21,2,2 c19,4,0|d1b31590fecda130f6f31d151c6debbe|e35ed039d7deb2d9ab086184526d2166|329,69=91,91,86,164,127,235",
        "k3,3,1 k5,3,1 b7,3,1 k1,6,3 b4,9,1 c5,9,1 o7,9,1 m10,9,1 k2,12,3 o4,12,3 k7,12,3 c17,4,3 c19,4,3 c17,6,1 c20,6,1|a041356e036b7d33dfff45c3dc5b8074|317dec6544297fb5542d7032017898c1|35,127=184,178,175,127,188,239",
        "o0,0,1 b3,0,1 b4,0,1 c3,13,3 b5,13,3 m6,13,3 m7,13,3 o8,13,3 c3,16,1|0c86d6c516f9e8e61f0758d525e541d1|5c29aa061417cdfc80082215efc3cd7c|16,19=188,190,193,76,76,233",
        "k1,0,2 m3,0,2 k4,0,2 k6,0,2 k3,3,0 c5,3,0 b7,3,0 c8,3,0 b10,3,0 c4,6,2 m6,6,2 b0,9,0 o1,9,0 k4,9,0 b6,9,0 m7,9,0 b1,12,2 k4,12,2 k6,12,2 o8,12,2 o2,15,0 m5,15,0 c6,15,0 m9,15,0 c18,1,2 c20,1,2 c22,1,2 c19,3,0|4fb47d77cf1052d63f7b2c38e0476ecf|42a00042e20ec0a9645372aeb4f03bab|73,124=230,215,174,127,230,202",
        "m2,0,3 c3,0,3 o5,0,3 b8,0,3 c0,3,1 o4,3,1 b7,3,1 o9,3,1 o12,3,1 k0,6,3 o4,6,3 o1,10,3 k4,10,3 k6,10,3 m8,10,3 k9,10,3 k1,14,3 b3,14,3 m4,14,3 c19,6,3 c21,6,3 c23,6,3 c17,8,1 c19,8,1 c22,8,1|0df94d857382f967a2e2090da836c2a7|272fadbb4b664f495a231fc5527aef84|340,120=25,107,76,127,130,255",
        "o1,0,1 m4,0,1 c5,0,1 b7,0,1 c8,0,1 c0,4,3 k2,4,3 c4,4,3 o7,4,3 c1,8,3 b3,8,3 b6,8,3 b7,8,3 b8,8,3 k3,11,1 b5,11,1 b2,14,3 m3,14,3 k4,14,3 k4,17,1 b6,17,1 m7,17,1 b9,17,1 c10,17,1 c18,4,3 c18,6,1|ba521fcc2ffc22c7375823e33f531aed|dfa14255e6d824af46667802b89852e0|301,105=80,80,76,127,164,235",
        "b0,0,2 m1,0,2 b3,0,2 o4,0,2 m7,0,2 b2,3,0 c3,3,0 b5,3,0 b0,6,0 b1,6,0 c2,6,0 o1,13,2 c4,13,2 m6,13,2 b7,13,2 o0,16,0 c4,16,0 b6,16,0 b9,16,0 c19,6,2 c21,6,2 c18,8,0|7d27d20deb6598f4dbb452c27d9ee566|e21c0a5edb56a703d105449060746d7c|104,284=19,88,63,130,127,255",
        "b4,0,3 k7,0,3 k10,0,3 o3,4,1 m8,4,1 m9,4,1 k10,4,1 c12,4,1 c0,7,3 o2,7,3 c5,7,3 m7,7,3 o10,7,3 c1,10,1 o3,13,3 o6,13,3 o3,16,1 b6,16,1 b7,16,1 c10,16,1 c18,1,3 c20,1,3 c22,1,3 c17,3,1 c19,3,1 c21,3,1|bce6a9678d8f2fd4888a7ac4d8f417e8|9283f4f3838bbaa1bf8d0352a42aef8a|179,13=80,80,76,127,127,255",
        "k4,0,1 b7,0,1 b3,4,1 o5,4,1 o8,4,1 c0,7,1 b2,7,1 c3,7,1 b5,7,1 k6,7,1 o2,10,3 b7,10,3 k8,10,3 o10,10,3 c17,6,3 c17,8,1 c19,8,1 c21,8,1|f9bb334a05cf6c6610e345462bfb43dc|b3f57f46ee1510751a6e9c35b122b2b3|277,101=0,0,0,56,127,233",
        "m1,4,1 m2,4,1 k3,4,1 k2,7,3 k3,10,1 c5,10,1 m8,10,1 c10,10,1 m1,13,3 c18,5,3 c17,7,1 c19,7,1|fbe48362853dcfcfaee797b609cee988|38e9a59161c757661fda6993c6d1884b|87,164=80,80,76,150,98,235",
        "k3,0,3 c5,0,3 m2,3,1 c3,3,1 c5,3,1 k7,3,1 b9,3,1 c17,2,3 c19,2,3 c22,2,3 c19,4,1 c21,4,1|922ccbc3eab86d9dc80c46c10d74565a|5a65375f086d1ff87ab59dcd075b3a20|359,70=80,80,76,127,90,235",
        "m0,0,2 k1,0,2 m3,0,2 k3,3,0 o5,3,0 o0,6,2 c4,6,2 m8,6,2 b9,6,2 o10,6,2 k2,10,0 b1,13,2 o2,13,2 m5,13,2 c8,13,2 c4,16,0|664df3e54fe69c0f0402832e7fd28815|374ca0ec34e32bf91953862ee3f829cd|33,186=46,37,33,64,154,235",
        "k2,0,3 o0,3,1 k3,3,1 c2,6,1 k0,10,3 o2,10,3 k5,10,3 o8,10,3 b0,13,1 c3,13,1 c5,13,1 o7,13,1 c10,13,1 c17,1,3 c19,1,3 c18,3,1 c20,3,1 c22,3,1|3f92278fc0f71ceb3bbd03d8049050c0|6a4fd882768a85cede0811d147b98fa2|131,213=91,91,86,127,132,254",
        "b4,3,1 o5,3,1 c8,3,1 c1,6,3 m3,9,1 c4,9,1 k2,12,3 c1,15,1 b3,15,1 o5,15,1|662e34c56993af5508f5e5b0f39233dd|f115a3f74db9503d55e4c88bac23d1c6|50,146=223,166,58,127,127,253",
        "b3,0,3 b4,0,3 o2,3,1 b5,3,1 c1,6,3 c3,6,3 o1,10,3 m4,10,3 m5,10,3 k6,10,3 k8,10,3 o3,14,3 m6,14,3 k8,14,3 o11,14,3 m14,14,3|8ed921f83c1c50ccc664708ccac28a64|cace9ef9a32557ab873f7d13d95af044|56,251=174,186,198,127,127,255",
        "k0,0,2 c4,0,2 b6,0,2 o7,0,2 o3,3,0 k6,3,0 k8,3,0 k10,3,0 b4,6,2 c7,6,2 c9,6,2 m1,10,0 c3,10,0 c5,10,0 m7,10,0 m2,14,0 b3,14,0 c18,1,2 c21,1,2 c19,3,0 c21,3,0|23e0acf5272a87b9b4dbc12bddc45931|ce1d477c80306829be7ca1c6861d9322|103,64=140,142,145,127,66,239",
        "o1,0,3 c6,0,3 o8,0,3 m11,0,3 o4,3,1 b7,3,1 b9,3,1 k2,6,3 o4,6,3 c7,6,3 o9,6,3 m0,9,1 c3,12,3 k7,12,3 k9,12,3 b13,12,3 o2,15,1 c18,5,3 c20,5,3 c17,7,1|aa136a08fc13f5c8217303afd68ca9de|5b1d45dbdef581261223a2438b6c2dad|36,21=93,84,83,127,127,255",
        "m2,4,2 o5,4,2 k8,4,2 o3,7,0 c8,7,0 m10,7,0 m12,7,0 c1,10,0 b3,10,0 k4,10,0 c6,10,0 m3,14,2 o4,14,2 k7,14,2 k9,14,2 b12,14,2 c1,17,0 m3,17,0 c4,17,0 m7,17,0 c19,0,2 c21,0,2 c19,2,0|369f40ff35f6368be0d142d103d7e7ff|1a7cdddb9b8badc68e28683a062a6bd4|82,253=188,190,193,76,178,233",
        "m0,0,2 b2,3,0 m3,3,0 m0,6,2 c1,6,2 b4,9,0 o5,9,0 k8,9,0 c10,9,0 c0,12,2 m2,12,2 m3,12,2 c4,12,2 k1,15,0 m3,15,0 k5,15,0 c18,4,2 c20,4,2 c17,6,0 c19,6,0 c21,6,0|e0a3a063db6d9f3833b7422eb476c61f|93ae96abd1999ea5aa2d3fe287689d4d|291,134=31,31,31,76,76,233",
        "b2,3,0 m4,3,0 m5,3,0 m2,6,0 m3,6,0 k6,6,0 k8,6,0 k1,9,2 o3,9,2 k6,9,2 o0,12,0 o3,12,0 m6,12,0|f5c81f5f5eacdf71be81320d5595a088|c5260a5c108f5f5cc907e321449fa5a7|89,87=70,70,67,163,127,250",
        "m2,0,3 c2,3,1 c2,10,3 b4,10,3 c5,10,3 b7,10,3 o8,10,3 o4,13,1 b7,13,1 c8,13,1 c18,2,3 c19,4,1|36cb496b68c8ed890bd66e312d5c6429|a64b56e1700ad276cfb3b226e841b5a0|52,186=16,63,50,127,151,253",
        "k2,0,2 b6,0,2 o3,3,0 k7,3,0 b9,3,0 o10,3,0 b1,6,2 b4,6,2 b7,6,2 k9,6,2 c2,9,0 b4,9,0 o5,9,0 c8,9,0 m1,12,2 o2,12,2 b6,12,2|78db67012c8569dde557903065eec8a0|65971c441e9e10078e271d5ea34dbc65|113,178=112,104,98,176,176,234",
        "c3,0,0 o5,0,0 o8,0,0 k0,4,2 c3,7,0 c5,7,0 o3,10,2 k6,10,2 c10,10,2 m13,10,2 o4,13,0 o7,13,0 c19,4,2 c19,6,0|01a8d40f143dc18c62248cbab839eec5|f1221079368cde3c2e783a13898de860|31,64=178,73,55,127,127,255",
        "k2,0,0 b4,0,0 c5,0,0 k7,0,0 b1,7,0 o3,7,0 c6,7,0 o2,10,2 m6,10,2 o7,10,2 b10,10,2 k11,10,2 k1,13,0 o3,13,0 b6,13,0 o8,13,0 c18,2,2 c20,2,2 c22,2,2 c18,4,0|4544b9030566c33e386a71785a6776cc|48af0546fa4e7e569f19b5d8ed5c1d4a|77,133=172,173,175,127,127,255",
        "b4,0,3 o5,0,3 b3,3,1 k4,3,1 m1,14,3 c18,0,3 c21,0,3 c19,2,1 c21,2,1|ac5ec173b44862d9e4c18c5f1207b2ad|ef957eb1fd6839987261382639f5e3ec|343,59=101,103,107,127,152,253",
        "o1,0,1 b3,4,3 o6,4,3 c9,4,3 o1,7,3 m4,10,1 m5,10,1 b6,10,1 c7,10,1 c1,13,3 m0,16,1 b1,16,1 o2,16,1 o5,16,1 b8,16,1 c17,2,3 c19,2,3 c21,2,3 c19,4,1 c21,4,1 c23,4,1|ae41d9bf6616ed2031e3f05af6cda889|02b6677569c5587d182acd7d950877b3|346,55=25,107,76,127,124,255",
        "o0,0,3 m3,0,3 c4,0,3 o6,0,3 b9,0,3 b2,3,1 m4,6,3 c18,1,3 c18,3,1|29c5d707b1ccb0987ec1cc9ecae7bea2|d8af5e85d744734c82b703319eef7a2b|28,15=93,84,83,136,115,254",
        "b2,4,1 m3,4,1 k4,4,1 k6,4,1 c8,4,1 m0,7,3 m1,7,3 k2,7,3 c4,7,3 k7,7,3 o3,10,1 b6,10,1 b7,10,1 c0,13,3 k2,13,3 m4,13,3 b5,13,3 b6,13,3 c18,0,3 c20,0,3 c22,0,3 c19,2,1 c21,2,1|7fce3c2d7a677ac14684808127da162e|a803802e1cf1ac24bfd6b84c5279a506|319,57=43,128,94,89,139,249",
        "m2,3,1 k5,3,1 k7,3,1 m4,6,1 k5,6,1 k7,6,1 o2,9,3 o6,9,3 m9,9,3 b10,9,3 b2,12,1 c17,3,3 c17,5,1|ab9ef3113544bd86f397ef968a61c433|a7ac717904d52f14e39dab38697cb145|147,149=35,35,35,40,128,186",
        "c4,0,2 m8,0,2 o3,3,0 o6,3,0 m9,3,0 k10,3,0 o2,6,0 k7,6,0 k9,6,0 c11,6,0 c3,9,2 b5,9,2 k6,9,2 o8,9,2 o3,12,0 m6,12,0|ee7ec0c56e6e0708f627e99221c181be|2930dbe7e1d23f85b4bd2ae965657478|68,65=172,173,175,76,127,244",
        "o1,0,2 c3,3,0 c7,3,0 o9,3,0 k4,9,0 k6,9,0 c19,2,2 c21,2,2 c19,4,0|0297f2d03ede8fbef44f38001cab1718|62e7d0bed5a999487dd459c3d63d2e00|328,84=230,215,174,127,90,249",
        "k1,0,2 k3,0,2 b1,3,0 m2,6,2 k3,6,2 c17,2,2 c19,2,2 c19,4,0 c21,4,0 c23,4,0|e5362897096c3d3998e6134d20668061|c7d54ab748009b1f03ab6d09c099f9b6|315,88=16,63,50,127,130,255",
        "m1,0,3 k2,0,3 m4,0,3 b5,0,3 k1,4,3 b3,4,3 m4,4,3 b5,4,3 o3,7,3 c6,7,3 c4,10,1 b1,13,3 b2,13,3 m3,13,3 b6,13,3 o2,16,1 c17,5,3 c18,7,1|c1bfe4ee99c8c7da15b2636bd2441b1d|7738a323a7d17927bee860849ed21c2b|103,126=184,178,175,124,159,251",
        "o1,0,3 b6,0,3 m7,0,3 k8,0,3 c2,3,1 o4,3,1 m7,3,1 o1,6,3 b4,6,3 b5,6,3 m8,6,3 b9,6,3 b0,9,1 b3,9,1 c4,9,1 c2,12,3 m4,12,3|32478aa132e128eeba295fbaf85a4cdf|13e24d0bc8836adf32f357ac7ac7ab01|42,222=16,63,50,127,213,221",
    };

    /// <summary>A picture of ours as bytes, red, green, blue and alpha, from the top left. Enough of PNG for the files in res/.</summary>
    private static byte[] Png(string name, out int wide)
    {
        byte[] d = File.ReadAllBytes("Torchship/res/" + name + ".png");
        Func<int, int> big = i => d[i] << 24 | d[i + 1] << 16 | d[i + 2] << 8 | d[i + 3];
        int high = big(20); wide = big(16);
        if (d[24] != 8 || d[25] != 6 || d[28] != 0) throw new Exception(name + " is not a plain RGBA picture");
        MemoryStream packed = new MemoryStream();
        for (int i = 8; i < d.Length; i += 12 + big(i)) if (Encoding.ASCII.GetString(d, i + 4, 4) == "IDAT") packed.Write(d, i + 8, big(i));
        packed.Position = 2;                    // past zlib's own two bytes
        MemoryStream raw = new MemoryStream();
        using (DeflateStream z = new DeflateStream(packed, CompressionMode.Decompress)) z.CopyTo(raw);
        byte[] r = raw.ToArray(), px = new byte[wide * high * 4];
        int line = wide * 4;
        for (int y = 0; y < high; y++)
            for (int x = 0; x < line; x++)
            {
                int left = x < 4 ? 0 : px[y * line + x - 4], up = y == 0 ? 0 : px[(y - 1) * line + x], both = x < 4 || y == 0 ? 0 : px[(y - 1) * line + x - 4], p = left + up - both;
                int a = Math.Abs(p - left), b = Math.Abs(p - up), c = Math.Abs(p - both), way = r[y * (line + 1)];
                px[y * line + x] = (byte)(r[y * (line + 1) + 1 + x] + (way == 0 ? 0 : way == 1 ? left : way == 2 ? up : way == 3 ? (left + up) / 2 : a <= b && a <= c ? left : b <= c ? up : both));
            }
        return px;
    }

    private static void PipeChecks()
    {
        Console.WriteLine("The pipes between standing heaters");
        const int W = 26 * 16, H = 24 * 16;
        int wide;
        byte[] pipes = Png("ItmTsHeaterPipes", out wide), pipesN = Png("ItmTsHeaterPipesn", out wide);
        Dictionary<char, ElectrojetModel.Heater> kinds = new Dictionary<char, ElectrojetModel.Heater>();
        foreach (ElectrojetModel.Heater h in ElectrojetModel.Heaters) kinds[char.ToLowerInvariant(h.Key["Heater".Length])] = h;
        Func<string, string, bool, byte[]> look = (key, l, normal) =>
        {
            int w; byte[] alone = Png("ItmTs" + key + (normal ? "n" : ""), out w);
            return l == null ? alone : PipeModel.Compose(Array.Find(ElectrojetModel.Heaters, h => h.Key == key), alone, l, normal ? pipesN : pipes, pipes, normal);
        };
        // The heaters of a layout, somewhere on a ship; those with an odd turn stand on their sides there.
        Func<string, List<PipeModel.Stand>> read = line =>
        {
            List<PipeModel.Stand> all = new List<PipeModel.Stand>();
            foreach (string one in line.Split('|')[0].Split(' '))
            {
                string[] n = one.Substring(1).Split(',');
                ElectrojetModel.Heater h = kinds[one[0]];
                double x = int.Parse(n[0]) + (h.Rows[0].Length - 1) / 2.0, y = int.Parse(n[1]) + 1; int turn = int.Parse(n[2]);
                all.Add(turn % 2 == 0 ? new PipeModel.Stand { Kind = h, X = 40.5 + x, Y = 7.5 - y, Turn = turn } : new PipeModel.Stand { Kind = h, X = y - 60.5, Y = x + 3.5, Turn = turn });
            }
            return all;
        };
        MD5 md5 = MD5.Create();
        Func<byte[], string> sum = b => BitConverter.ToString(md5.ComputeHash(b)).Replace("-", "").ToLowerInvariant();
        int wrong = 0, dots = 0; string first = ""; HashSet<string> seen = new HashSet<string>();
        foreach (string line in Layouts)
        {
            string[] part = line.Split('|'), names = part[0].Split(' ');
            byte[] px = new byte[W * H * 4], nm = new byte[W * H * 4];
            for (int i = 0; i < nm.Length; i += 4) { nm[i] = nm[i + 1] = 127; nm[i + 2] = nm[i + 3] = 255; }
            List<PipeModel.Stand> all = read(line);
            string[] looks = PipeModel.Join(all);
            for (int i = 0; i < all.Count; i++)
            {
                seen.Add(all[i].Kind.Key + looks[i]);
                byte[] a = look(all[i].Kind.Key, looks[i], false), n = look(all[i].Kind.Key, looks[i], true);
                string[] at = names[i].Substring(1).Split(',');
                int w = all[i].Kind.Rows[0].Length * 16, x0 = 16 * int.Parse(at[0]), y0 = 16 * int.Parse(at[1]); bool down = all[i].Turn >= 2;
                for (int y = 0; y < 48; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int from = 4 * (y * w + x), to = 4 * ((y0 + (down ? 47 - y : y)) * W + x0 + (down ? w - 1 - x : x));
                        if (a[from + 3] == 0) continue;
                        for (int c = 0; c < 4; c++) { px[to + c] = a[from + c]; nm[to + c] = down && c < 2 ? (byte)(254 - Math.Min((int)n[from + c], 254)) : n[from + c]; }
                    }
            }
            string[] dot = part[3].Split(',', '=');
            int spot = 4 * (int.Parse(dot[1]) * W + int.Parse(dot[0])); bool good = true;
            for (int c = 0; c < 3; c++) good &= px[spot + c] == byte.Parse(dot[2 + c]) && nm[spot + c] == byte.Parse(dot[5 + c]);
            if (good) dots++;
            if (sum(px) != part[1] || sum(nm) != part[2]) { if (wrong++ == 0) first = line + " " + string.Join(" ", looks); }
        }
        True(Layouts.Length + " layouts of up to 30 heaters, in the four turns: every pixel and every normal as the artist's script has them (" + seen.Count + " different pictures)" + (wrong == 0 ? "" : "; " + wrong + " are not, first " + first), wrong == 0);
        True("  and the pixel written down for each", dots == Layouts.Length);

        List<string> off = new List<string>();
        foreach (ElectrojetModel.Heater h in ElectrojetModel.Heaters)
            foreach (string form in new[] { "", "Off", "Dmg", "n" })
            {
                int w; byte[] alone = Png("ItmTs" + h.Key + form, out w), again = PipeModel.Compose(h, alone, h.Outlet == 1 ? ".-.a01--v.-" : h.Rows[0].Length == 2 ? ".a01--v.-" : ".a01--v", form == "n" ? pipesN : pipes, pipes, form == "n");
                for (int i = 0; i < alone.Length; i++) if (alone[i] != again[i]) { off.Add(h.Key + form); break; }
            }
        True("the lone heater's own pipe laid on it again changes nothing, on, off, broken and for the light" + (off.Count == 0 ? "" : ": not so for " + string.Join(", ", off)), off.Count == 0);

        Func<string, string[]> join = l => PipeModel.Join(read(l));
        True("one alone, or two that do not touch, a quarter turn apart, or back to back, have the picture they come with", Array.TrueForAll(new[] { "b0,0,0", "o0,0,3", "k0,0,0 b3,0,0", "b0,0,0 b1,0,1", "b0,3,0 b0,0,0", "m0,0,0 k0,3,2", "c0,0,0 b2,1,0" }, l => Array.TrueForAll(join(l), x => x == null)));
        string[] pair = join("b0,0,0 k1,0,0"), facing = join("m0,0,2 m0,3,0");
        True("a barrel with a kiln on its right: one pipe, down at the left end; the barrel loses the mark at that foot", pair[0] == "r.a01-ov" && pair[1] == ".a01o--.-");
        True("two modules head to head share one way down, each drawing its half", facing[0] == ".b11--h" && facing[1] == ".a11--h");
        string[] over = join("c0,0,2 c1,2,0");
        True("two Compressores over one row that both have their outlets on: the pipe is on that row", over[0].StartsWith("n.") && over[1].StartsWith("n."));
        // The same ship turned: the same pictures, but that which row is the upper one, and so where the way down is, goes by the screen.
        List<PipeModel.Stand> ship = read("k0,0,0 o2,0,0 b5,0,0 m6,0,0"), about = new List<PipeModel.Stand>();
        bool same = true;
        for (int q = 1; q < 4; q++)
        {
            about.Clear();
            foreach (PipeModel.Stand s in ship) about.Add(new PipeModel.Stand { Kind = s.Kind, X = q == 1 ? -s.Y : q == 2 ? -s.X : s.Y, Y = q == 1 ? s.X : q == 2 ? -s.Y : -s.X, Turn = s.Turn + q });
            string[] now = PipeModel.Join(about), then = PipeModel.Join(ship);
            if (q == 1) for (int i = 0; i < now.Length; i++) same &= now[i] == then[i];
            else for (int i = 0; i < now.Length; i++) same &= (now[i] == null) == (then[i] == null);
        }
        True("a row turned with its ship is still one row", same);
        bool refused = false;
        try { PipeModel.Compose(kinds['b'], look("HeaterKiln", null, false), ".a01--v", pipes, pipes, false); } catch (ArgumentException) { refused = true; }
        True("a picture of the wrong size is refused", refused);
    }
}
