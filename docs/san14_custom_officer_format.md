# San14 Custom Officer Format Notes

Steam版『三國志14』の新武将登録データ `editdataex.s14` について、ローカル実データから確認した仕様メモです。未解析の領域は必ずそのまま保持し、既知オフセットだけを書き換える方針にします。

## Paths

### 新武将登録データ

Steam Cloud ローカルキャッシュ:

```text
C:\Program Files (x86)\Steam\userdata\<steam-user-id>\872410\remote\editdataex.s14
```

このPCで確認したパス:

```text
C:\Program Files (x86)\Steam\userdata\1601395456\872410\remote\editdataex.s14
```

同じフォルダに `edithpdataex.s14` が存在します。役割は未確定なので、ツールでは保存前バックアップ対象に含めますが、現時点では編集しません。

### 顔CGデータ

公式顔登録ツールの出力先:

```text
%USERPROFILE%\OneDrive\ドキュメント\KoeiTecmo\SAN14\ADD_FACE
```

一般的なREADME記載位置:

```text
%USERPROFILE%\Documents\KoeiTecmo\San14\ADD_FACE
```

重要ファイル:

```text
ADD_FACE\ManageData.s14
ADD_FACE\NameSetting.txt
ADD_FACE\EDIT_KAO_L\EDIT_KAO_L_<slot>.s14.zp
ADD_FACE\EDIT_KAO_M\EDIT_KAO_M_<slot>.s14.zp
ADD_FACE\EDIT_KAO_S\EDIT_KAO_S_<slot>.s14.zp
```

## editdataex.s14

確認したファイル長:

```text
173850 bytes = 1159 bytes * 150 records
```

推定仕様:

- 新武将登録枠: 150件
- 1レコード: 1159 bytes
- 武将ID: 通常 `3001 + recordIndex`
- 空きレコード: `ID=0`、`flag=4`、能力値5項目が `50`、その他は概ね `0`

## Mapped Record Offsets

文字列は UTF-16LE です。`0x0047` 以降には2バイト境界でない `uint16` が混ざるため、表のオフセットは必ずバイト単位で扱います。

| Offset | Size | Type | Meaning |
| --- | ---: | --- | --- |
| `0x0000` | 2 | `uint16` | Officer ID。通常 `3001 + recordIndex` |
| `0x0002` | 2 | `uint16` | Record flag。使用/空きとも `4` を確認 |
| `0x0004` | 6 | UTF-16LE, 3 chars | 姓/名前1 |
| `0x000A` | 6 | UTF-16LE, 3 chars | 名/名前2 |
| `0x0010` | 6 | UTF-16LE, 3 chars | 字/通称/追加名 |
| `0x0016` | 14 | UTF-16LE, 6 chars + NUL | 読み1 |
| `0x0024` | 14 | UTF-16LE, 6 chars + NUL | 読み2 |
| `0x0032` | 14 | UTF-16LE, 6 chars + NUL | 読み3 |
| `0x0040` | 2 | `uint16` | 顔ID |
読み1・読み2は姓＋名の読みを最大12文字で分割して格納し、読み3は字・通称の読みとして独立して保持する。各14バイト領域の末尾2バイトは必ずNUL終端にする。7文字目まで埋めるとゲームが次の読み領域を読み越し、その領域を再度連結して表示するため、境界部分が重複する。

| `0x0042` | 1 | `byte` | 性別。`0=男`, `1=女` |
| `0x0043` | 1 | `byte` | 生年 |
| `0x0045` | 2 | `uint16`, unaligned | 没年 |
| `0x0047` | 2 | `uint16`, unaligned | Officer ID 複製値 |
| `0x0049` | 2 | `uint16`, unaligned | 父親ID候補 |
| `0x004B` | 2 | `uint16`, unaligned | 母親ID候補 |
| `0x004D` | 2 | `uint16`, unaligned | 配偶者ID候補 |
| `0x004F` | 2 | `uint16`, unaligned | 義兄弟/関係ID候補 |
| `0x0051` | 2 | `uint16`, unaligned | 親愛/嫌悪など人物関係ID候補。要追加検証 |
| `0x0074` | 1 | `byte` | 統率 |
| `0x0075` | 1 | `byte` | 武力 |
| `0x0076` | 1 | `byte` | 知力 |
| `0x0077` | 1 | `byte` | 政治 |
| `0x0078` | 1 | `byte` | 魅力 |
| `0x0079` | 2 | `uint16`, unaligned | 個性1 |
| `0x007B` | 2 | `uint16`, unaligned | 個性2 |
| `0x007D` | 2 | `uint16`, unaligned | 個性3 |
| `0x007F` | 2 | `uint16`, unaligned | 個性4 |
| `0x0081` | 2 | `uint16`, unaligned | 個性5 |
| `0x008B` | 2 | `uint16`, unaligned | 陣形マスク/値。`0x0002=魚鱗` を確認 |
| `0x008F` | 1 | `byte` | 戦法1 |
| `0x0090` | 1 | `byte` | 戦法2 |
| `0x0091` | 1 | `byte` | 戦法3 |
| `0x0092` | 1 | `byte` | 戦法4 |
| `0x0093` | 1 | `byte` | 戦法5 |
| `0x0094` | 1 | `byte` | 戦法6 |
| `0x0095` | 1 | `byte` | 戦法7候補 |
| `0x0096` | 1 | `byte` | 戦法8候補 |
| `0x0097` | 1 | `byte` | 戦法9候補 |
| `0x0098` | 1 | `byte` | 戦法10候補 |
| `0x0099` | 1 | `byte` | 主義。`1=王道` を確認 |
| `0x009A` | 1 | `byte` | 政策ID。`50=先従隗始` を確認 |
| `0x009B` | 1 | `byte` | 政策Lv |
| `0x009C` | 1 | `byte` | 口調/声。`10=勇敢女` を確認 |
| `0x009D` | variable | UTF-16LE, unaligned | 列伝 |

## Verification Sample

ユーザー提示画面の「原紫睦月」は `recordIndex=137`, `ID=3138` と一致しました。

| Field | Value |
| --- | --- |
| 顔ID | `7212` = ADD_FACE file slot `212` / official no `0213` |
| 性別 | `1` = 女 |
| 生没年 | `195-293`, 寿命 `99` |
| 母親ID | `3071`。ローカル登録名 `卍楓魔` と一致 |
| 能力 | 統率97 / 武力97 / 知力100 / 政治98 / 魅力97 |
| 個性 | `14=奸雄`, `67=飛将`, `151=伏龍`, `264=共鳴`, `261=無双` |
| 陣形 | `2=魚鱗` |
| 戦法 | `26=矢嵐`, `94=魏武の強`, `54=聡明剛毅`, `147=乱射乱撃`, `88=沈毅大略`, `19=治療` |
| 主義/政策/声 | `1=王道`, `50=先従隗始`, `Lv3`, `10=勇敢女` |

## Face IDs

公式/カスタムの ADD_FACE は次の式で参照されます。

```text
faceId = 0x1B58 + addFaceSlot
```

Internal file slot = FaceId - 0x1B58. The official S14FaceTool list number is one-based: FaceNo = file slot + 1.

確認例:

| ADD_FACE file slot | Official CG no | Face ID |
| ---: | ---: | ---: |
| 62 | 0063 | `0x1B96` / 7062 |
| 73 | 0074 | `0x1BA1` / 7073 |
| 206 | 0207 | `0x1C26` / 7206 |
| 212 | 0213 | `0x1C2C` / 7212 |

このPCでは `ADD_FACE` slot `0-307` の使用を確認しました。

## ADD_FACE Management

`ManageData.s14`:

```text
3000 bytes = 1000 slots * 3 bytes
```

確認値:

```text
使用中: 01 00 00
空き:   00 00 00
```

`NameSetting.txt`:

- 1000行
- 行番号が ADD_FACE slot
- 公式顔ツールで表示される管理名

## Face CG Container

顔CGは `zp1` ラッパーです。

| Offset | Type | Meaning |
| --- | --- | --- |
| `0x00` | ASCII | `zp1\0` |
| `0x04` | `uint32` | 展開後サイズ |
| `0x08` | `uint32` | chunk size。確認値 `262144` |
| `0x0C` | `uint32` | chunk count |
| `0x10` | `uint32[]` | 圧縮ブロックサイズ。各値は4-byte prefix込み |

圧縮データは `0x800` から始まり、各ブロックは zlib です。

展開後データは `GT1G0600` で始まります。

確認した展開後サイズ:

- `EDIT_KAO_L` / `EDIT_KAO_M`: `1398428` bytes
- `EDIT_KAO_S`: `175076` bytes

プレビュー用の実データ開始位置:

| Kind | Size | Format | Mip chain bytes | Data start |
| --- | ---: | --- | ---: | ---: | ---: |
| L/M | 1024x1024 | BC3/DXT5-like | `1398096` | `0x14C` |
| S | 512x512 | BC1/DXT1-like | `174760` | `0x13C` |

したがって、GT1Gヘッダ直後の固定位置ではなく、`rawLength - mipChainBytes` で画像本体の開始を求める必要があります。

## Game / Editor Comparison Notes

The following rows were compared between the in-game officer screen and the editor. These are observation records, not inferred mappings.

| Officer ID | Editor name | Editor yomi | Game name / yomi | Policy ID | Game policy | Policy Lv | Result |
| ---: | --- | --- | --- | ---: | --- | ---: | --- |
| `3002` | 風待鈴音 | カザマチスズネ | 風待鈴音 / カザマチスズネ | `50` | 先従隗始 | `5` | Matched |
| `3003` | 地蟲紗羅 | ジムシサラ | 地蟲紗羅 / ジムシサラ | `48` | 上兵伐謀 | `5` | Matched |
| `3010` | 甲賀弾正 | コウガダンジョウ | 甲賀弾正 / コウガダンジョウ | `48` | 上兵伐謀 | `3` | Matched |
| `3027` | 鶴殿莉奈 | ウドノリナ | 鶴殿莉奈 / ウドノリナ | — | 文事武備 | `5` | Partial; policy ID pending |

Confirmed policy mappings from the comparison screenshots:

| Policy ID | Game display name | Evidence |
| ---: | --- | --- |
| `46` | 三軍強化 | 如月霞・室賀子音 |
| `48` | 上兵伐謀 | 夜朱虎・如月紫苑・雨夜時雨 |
| `49` | 経世済民 | 甲賀魔姫・望月千代 |
| `50` | 先従隗始 | 風待鈴音ほか |
## Tool Safety Rules

1. San14本体を終了してから保存する。
2. 保存前に必ずタイムスタンプ付きバックアップを作る。
3. 未知バイトは保持する。
4. 追加は既存レコードをテンプレートとして複製し、ID・名前・読み・顔ID・能力・列伝など既知項目だけを変更する。
5. 削除はローカルで確認した空きテンプレートに置き換える。
6. 顔データを触る場合は `ManageData.s14`, `NameSetting.txt`, `EDIT_KAO_*` もバックアップ対象にする。