"""우기 1.0.1 스토어 문안 9개 언어 — copy_all.json 을 만든다(글자 수 검사 포함). 한국어는 지금 Play 에 올라가 있는 글이 정본.
12-19: 앱 화면도 9개 언어가 되어 「앱 화면은 한국어」 문장을 「기기 언어로」로 · 새 기능 첫 줄 · 단추 이름 · 낱말을 앱 번역(woogy-app tools/app_i18n/tr)과 같게."""
import json, os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
C = {}
C['ko'] = dict(
    play_name='우기 - 우리동네 기부천사',
    play_short='카드를 넘기며 이웃의 사연을 만나고, 필요한 물건값을 동네 가게에 직접 이체해 도와요.',
    ios_name='우기 : 우리동네 기부천사',
    ios_subtitle='내 동네 이웃의 사연, 대신 결제',
    ios_promo='카드를 넘기다 하트를 누르면, 이웃에게 필요한 물건값을 동네 가게에 직접 이체해 도와요. 사용 인증과 감사 인사가 건마다 돌아와요.',
    ios_keywords='이웃,나눔,동네,가게,사연,스와이프,대신결제,물품,도움,따뜻한,온도,QR,함께',
    whats_new='· 앱 화면이 기기 언어에 맞춰 9개 언어(한국어 · 영어 · 일본어 · 중국어 간체 · 번체 · 스페인어 · 베트남어 · 태국어 · 힌디어)로 보여요. 프로필 「언어」에서 직접 고를 수도 있어요.\n· 베트남어 · 태국어 · 힌디어로 된 기기에서도 위치 · 카메라 · 사진 허락 창이 그 언어로 보여요.\n· 로그인 · 가입 같은 화면에서 입력칸 위에서 옆으로 밀어도 뒤로 가요.',
    description=None,   # 아래 play_listing_now.json 의 지금 글
    shots=[
        ('이웃의 사연,<br>카드를 <em>밀어서</em> 넘겨요', '내 동네 반경 안 이웃의 사연만 보여요'),
        ('필요한 <em>물건</em>과<br>받을 가게를 한눈에', '현금이 아니라 물품 — 가게에서 전달해요'),
        ('동네 가게에<br><em>대신 결제</em>해요', '1인 건당 10만 원 이하 · 가게 계좌로 직접 이체'),
        ('<em>전달 번호 QR</em>로<br>가게에서 받아요', '연락처·계좌를 주고받을 일이 없어요'),
        ('사용 인증과<br><em>감사 인사</em>가 돌아와요', '내 도움이 닿은 곳을 건별로 확인해요'),
        ('그림 하나로만 만나요<br><em>서로 몰라요</em>', '이름·전화번호·사는 곳은 서로에게 가지 않아요'),
        ('내가 정하는<br><em>보는 범위</em>', '10km ~ 100km, 1km 단위로 조절해요'),
        ('가게는 같은 앱에서<br><em>가맹점 모드</em>', '로고를 두 번 누르면 초록 가게 화면으로'),
    ])
C['en'] = dict(
    play_name='Woogy - Neighborhood Angels',
    play_short="Swipe neighbors' stories and help by paying a local shop for what they need.",
    ios_name='Woogy: Neighborhood Angels',
    ios_subtitle='Help neighbors via local shops',
    ios_promo='Swipe through stories from neighbors near you and pay a local shop for the goods they need. A proof-of-use photo and a thank-you come back for every gift.',
    ios_keywords='neighbor,neighborhood,local shop,giving,kindness,swipe,stories,help,community,korea,goods,qr',
    whats_new='App screens now follow your phone\'s language: Korean, English, Japanese, Chinese (Simplified and Traditional), Spanish, Vietnamese, Thai and Hindi. You can also choose one under Profile > Language.\nPermission prompts for location, camera and photos now also appear in Vietnamese, Thai and Hindi. You can now swipe right to go back on screens like sign-in and sign-up, even when you start on a text field.',
    description="""Swipe to give — Woogy.

Swipe through story cards posted by neighbors near you. Tap ♥ on a card and you can pay a local shop for the goods your neighbor needs. A proof-of-use photo and a thank-you come back for every gift.

■ How it works
1. Swipe through stories from neighbors within the range you choose (10–100 km).
2. Tap ♥ on a card you care about — the shop's bank account appears. Send the cost of the goods to the shop with your banking app, then tap "I've sent it". (Up to 100,000 KRW per person per gift)
3. When the shop confirms the deposit, the recipient gets a pickup code (QR) and collects the goods at the shop. Money goes only to the shop.
4. A proof-of-use photo and a thank-you (hearts) come back to you.

■ You stay anonymous
Names, phone numbers and addresses are never shown to each other — only a chosen picture and a warmth score. Neighbors never need to exchange contacts or bank details.

■ Shops use the same app
In Shop mode, shops confirm deposits and scan the QR to hand over goods. They can also post free giveaways for neighbors.

■ Good to know
· Woogy never holds or receives money. Transfers go directly from the giver to the shop.
· During the pilot, each gift is limited to 100,000 KRW.
· Payments through Woogy are not legal donations, so no donation tax receipt is issued.
· Woogy is for neighborhoods in Korea. App screens follow your phone's language (Korean, English, Japanese, Chinese, Spanish, Vietnamese, Thai and Hindi), and you can change it under Profile > Language.
· Screens show sample stories and amounts.

Contact: master@woopang.com
Operated by QUE Co., Ltd.""",
    shots=[
        ('Swipe through stories<br>from your <em>neighbors</em>', 'Only people near you show up'),
        ('See what is needed<br>and <em>which shop</em>', 'Goods, not cash — handed over by the shop'),
        ('Pay <em>on their behalf</em><br>at a local shop', 'Up to 100,000 KRW per gift · bank transfer to the shop'),
        ('Pick up with<br>a <em>QR code</em>', 'No contacts or bank details exchanged'),
        ('Proof of use and<br><em>thank-yous</em> come back', 'See where your help landed, gift by gift'),
        ('Meet only as<br><em>a picture</em>', 'Names, phone numbers and addresses stay private'),
        ('You choose<br>your <em>range</em>', '10 km to 100 km, in 1 km steps'),
        ('Shops use the same app<br>in <em>Shop mode</em>', 'Double-tap the logo for the green shop screen'),
    ])
C['ja'] = dict(
    play_name='Woogy - ご近所の天使',
    play_short='近所の人のストーリーをめくり、必要な品物の代金を近所のお店に払って助けよう。',
    ios_name='Woogy: ご近所の天使',
    ios_subtitle='近所のお店で代わりに支払い',
    ios_promo='近所の人のストーリーをめくってハートを押すと、必要な品物の代金を近所のお店に代わりに支払えます。使用報告とお礼が1件ごとに届きます。',
    ios_keywords='近所,ご近所,お店,支援,助け合い,やさしさ,スワイプ,ストーリー,地域,韓国,代理支払い,QR',
    whats_new='アプリの画面が端末の言語で表示されるようになりました（韓国語・英語・日本語・中国語（簡体字・繁体字）・スペイン語・ベトナム語・タイ語・ヒンディー語）。プロフィールの「言語」から選ぶこともできます。\n位置情報・カメラ・写真の許可画面が、ベトナム語・タイ語・ヒンディー語でも表示されるようになりました。ログインや会員登録などの画面で、入力欄の上から右にスワイプしても戻れるようになりました。',
    description="""やさしさをスワイプで — Woogy（ウギ）。

近所の人が投稿したストーリーカードをめくって ♥ を押すと、その人に必要な品物の代金を近所のお店に代わりに支払えます。使用報告の写真とお礼が1件ごとに届きます。

■ 使い方
1. 自分で決めた範囲（10〜100km）に住む近所の人のストーリーカードをめくります。
2. 気になるカードで ♥ — お店の口座が表示されます。銀行アプリで品物の代金をお店に振り込み、「送りました」を押します。（1人1件10万ウォンまで）
3. お店が入金を確認すると、受け取る人に受け渡し番号（QR）が届き、お店で品物を受け取ります。お金はお店にだけ届きます。
4. 使用報告の写真とお礼（ハート）が届きます。

■ お互い匿名
名前・電話番号・住所はお互いに表示されません。見えるのは選んだアイコンと温度だけ。連絡先や口座をやり取りする必要はありません。

■ お店も同じアプリで
加盟店モードで入金を確認し、QRを読み取って品物を渡します。近所の人への無料のおすそ分けも投稿できます。

■ ご注意
・Woogyはお金を預かったり受け取ったりしません。振込は支援する人からお店へ直接行われます。
・試験運用中のため、1回の支援は10万ウォンまでです。
・Woogyでの代理支払いは法定の寄付金ではないため、寄付金控除の領収書は発行されません。
・Woogyは韓国の地域向けのサービスです。アプリの画面は端末の言語（日本語を含む9言語）で表示され、プロフィールの「言語」で変更できます。
・画面のストーリーや金額は説明用の例です。

お問い合わせ: master@woopang.com
運営: QUE Co., Ltd.""",
    shots=[
        ('近所の人のストーリーを<br><em>スワイプ</em>でめくる', '近くに住む人のストーリーだけ表示'),
        ('必要な<em>品物</em>と<br>受け取るお店がひと目で', '現金ではなく品物 — お店で手渡し'),
        ('近所のお店に<br><em>代わりに支払い</em>', '1件10万ウォンまで · お店の口座へ直接振込'),
        ('<em>QRコード</em>で<br>お店で受け取り', '連絡先や口座のやり取りは不要'),
        ('使用報告と<br><em>お礼</em>が届く', '支援が届いた先を1件ずつ確認'),
        ('アイコンだけで会う<br><em>お互い匿名</em>', '名前・電話番号・住所は相手に伝わりません'),
        ('自分で決める<br><em>表示範囲</em>', '10km〜100km、1km単位で調整'),
        ('お店も同じアプリで<br><em>加盟店モード</em>', 'ロゴを2回タップで緑のお店画面へ'),
    ])
C['zh-Hans'] = dict(
    play_name='Woogy - 邻里天使',
    play_short='滑动浏览邻居的故事，在附近商店替他们支付所需物品。',
    ios_name='Woogy: 邻里天使',
    ios_subtitle='在附近商店为邻居代付',
    ios_promo='滑动浏览附近邻居的故事，点爱心即可在附近商店替他们支付所需物品。每一笔都会收到使用凭证和感谢。',
    ios_keywords='邻居,邻里,商店,帮助,互助,善意,滑动,故事,社区,韩国,代付,物品,QR',
    whats_new='应用界面现在会跟随设备语言显示（韩语、英语、日语、简体中文、繁体中文、西班牙语、越南语、泰语、印地语），也可以在「个人资料」>「语言」中自行选择。\n位置、相机和照片的权限提示现在也支持越南语、泰语和印地语。在登录、注册等页面，从输入框上向右滑动也能返回。',
    description="""用滑动传递善意 — Woogy。

滑动浏览附近邻居发布的故事卡片，点 ♥ 就能在附近商店替邻居支付所需物品的费用。每一笔都会收到使用凭证照片和感谢。

■ 使用方法
1. 浏览你设定范围（10~100公里）内邻居的故事卡片。
2. 在打动你的卡片上点 ♥，就会显示商店的账户。用银行应用把物品费用转账给商店，再点「已转账」。（每人每次10万韩元以内）
3. 商店确认收款后，受助人会收到领取码（QR），到商店领取物品。钱只会进入商店。
4. 使用凭证照片和感谢（爱心）会回到你这里。

■ 彼此匿名
姓名、电话号码和住址不会显示给对方，只显示所选的头像和温度。邻居之间无需交换联系方式或账户。

■ 商家也用同一个应用
商家在商家模式中确认收款，扫描QR码交付物品，还可以发布免费送给邻居的礼物。

■ 请注意
· Woogy不保管也不收取任何款项，转账直接从帮助者转给商店。
· 试运营期间，每次帮助限10万韩元以内。
· 通过Woogy的代付不属于法定捐赠，因此不开具可用于抵税的捐赠收据。
· Woogy面向韩国的社区。应用界面会跟随设备语言显示（包括中文在内的9种语言），也可在「个人资料」>「语言」中更改。
· 画面中的故事和金额均为示例。

联系方式: master@woopang.com
运营: QUE Co., Ltd.""",
    shots=[
        ('滑动卡片<br>看见<em>邻居</em>的故事', '只显示你附近邻居的故事'),
        ('需要的<em>物品</em>和<br>领取商店一目了然', '不是现金而是物品 — 由商店交付'),
        ('在附近商店<br><em>替邻居付款</em>', '每人每次10万韩元以内 · 直接转账给商店'),
        ('凭<em>QR码</em><br>到商店领取', '无需交换联系方式或账户'),
        ('使用凭证和<br><em>感谢</em>会回到你这里', '逐笔查看你的帮助去了哪里'),
        ('只以头像相见<br><em>彼此匿名</em>', '姓名、电话、住址不会告诉对方'),
        ('自己决定<br><em>浏览范围</em>', '10~100公里，按1公里调整'),
        ('商家也用同一个应用<br><em>商家模式</em>', '双击标志进入绿色商家页面'),
    ])
C['zh-Hant'] = dict(
    play_name='Woogy - 鄰里天使',
    play_short='滑動瀏覽鄰居的故事，在附近商店替他們支付所需物品。',
    ios_name='Woogy: 鄰里天使',
    ios_subtitle='在附近商店為鄰居代付',
    ios_promo='滑動瀏覽附近鄰居的故事，點愛心即可在附近商店替他們支付所需物品。每一筆都會收到使用證明和感謝。',
    ios_keywords='鄰居,鄰里,商店,幫助,互助,善意,滑動,故事,社區,韓國,代付,物品,QR',
    whats_new='App 畫面現在會跟隨裝置語言顯示（韓文、英文、日文、簡體中文、繁體中文、西班牙文、越南文、泰文、印地文），也可以在「個人檔案」>「語言」中自行選擇。\n位置、相機和照片的權限提示現在也支援越南文、泰文和印地文。在登入、註冊等畫面，從輸入框上向右滑動也能返回。',
    description="""用滑動傳遞善意 — Woogy。

滑動瀏覽附近鄰居發布的故事卡片，點 ♥ 就能在附近商店替鄰居支付所需物品的費用。每一筆都會收到使用證明照片和感謝。

■ 使用方式
1. 瀏覽你設定範圍（10~100公里）內鄰居的故事卡片。
2. 在打動你的卡片上點 ♥，就會顯示商店的帳戶。用銀行App把物品費用轉帳給商店，再點「已轉帳」。（每人每次10萬韓元以內）
3. 商店確認收款後，受助者會收到領取碼（QR），到商店領取物品。錢只會進入商店。
4. 使用證明照片和感謝（愛心）會回到你這裡。

■ 彼此匿名
姓名、電話號碼和住址不會顯示給對方，只顯示所選的頭像和溫度。鄰居之間不需交換聯絡方式或帳戶。

■ 商家也用同一個App
商家在商家模式中確認收款，掃描QR碼交付物品，還可以發布免費送給鄰居的禮物。

■ 請注意
· Woogy不保管也不收取任何款項，轉帳直接從幫助者轉給商店。
· 試營運期間，每次幫助限10萬韓元以內。
· 透過Woogy的代付不屬於法定捐款，因此不開立可抵稅的捐款收據。
· Woogy以韓國的社區為對象。App畫面會跟隨裝置語言顯示（包括中文在內的9種語言），也可在「個人檔案」>「語言」中變更。
· 畫面中的故事和金額皆為範例。

聯絡方式: master@woopang.com
營運: QUE Co., Ltd.""",
    shots=[
        ('滑動卡片<br>看見<em>鄰居</em>的故事', '只顯示你附近鄰居的故事'),
        ('需要的<em>物品</em>和<br>領取商店一目了然', '不是現金而是物品 — 由商店交付'),
        ('在附近商店<br><em>替鄰居付款</em>', '每人每次10萬韓元以內 · 直接轉帳給商店'),
        ('憑<em>QR碼</em><br>到商店領取', '不需交換聯絡方式或帳戶'),
        ('使用證明和<br><em>感謝</em>會回到你這裡', '逐筆查看你的幫助去了哪裡'),
        ('只以頭像相見<br><em>彼此匿名</em>', '姓名、電話、住址不會告訴對方'),
        ('自己決定<br><em>瀏覽範圍</em>', '10~100公里，以1公里調整'),
        ('商家也用同一個App<br><em>商家模式</em>', '點兩下標誌進入綠色商家畫面'),
    ])
C['es'] = dict(
    play_name='Woogy - Ángeles del barrio',
    play_short='Desliza historias de vecinos y ayúdalos pagando en una tienda del barrio.',
    ios_name='Woogy: Ángeles del barrio',
    ios_subtitle='Ayuda a vecinos en tu barrio',
    ios_promo='Desliza historias de tus vecinos y paga en una tienda del barrio lo que necesitan. Por cada ayuda recibes una prueba de uso y un agradecimiento.',
    ios_keywords='vecinos,barrio,tienda local,ayuda,solidaridad,bondad,deslizar,historias,comunidad,corea,qr',
    whats_new='Las pantallas de la app ahora aparecen en el idioma de tu teléfono: coreano, inglés, japonés, chino (simplificado y tradicional), español, vietnamita, tailandés e hindi. También puedes elegirlo en Perfil > Idioma.\nLos avisos de permiso de ubicación, cámara y fotos ahora también aparecen en vietnamita, tailandés e hindi. En pantallas como inicio de sesión o registro, ahora puedes deslizar a la derecha para volver, aunque empieces sobre un campo de texto.',
    description="""Desliza para ayudar — Woogy.

Desliza las tarjetas con historias que publican tus vecinos. Toca ♥ en una tarjeta y podrás pagar en una tienda del barrio los productos que tu vecino necesita. Por cada ayuda recibes una foto que comprueba el uso y un agradecimiento.

■ Cómo funciona
1. Desliza historias de vecinos dentro del alcance que elijas (10–100 km).
2. Toca ♥ en la tarjeta que te llegue: aparece la cuenta bancaria de la tienda. Transfiere el precio de los productos con tu app del banco y toca «Ya lo envié». (Hasta 100.000 KRW por persona y por ayuda)
3. Cuando la tienda confirma el pago, quien recibe la ayuda obtiene un código de entrega (QR) y recoge los productos en la tienda. El dinero solo va a la tienda.
4. Te llegan una foto que comprueba el uso y un agradecimiento (corazones).

■ Nadie sabe quién eres
Los nombres, teléfonos y direcciones nunca se muestran entre usuarios: solo un dibujo elegido y su nivel de calidez. Los vecinos no necesitan intercambiar contactos ni cuentas.

■ Las tiendas usan la misma app
En el modo tienda, las tiendas confirman los pagos y escanean el QR para entregar los productos. También pueden publicar regalos gratuitos para los vecinos.

■ Ten en cuenta
· Woogy nunca guarda ni recibe dinero. Las transferencias van directamente de quien ayuda a la tienda.
· Durante la fase piloto, cada ayuda tiene un límite de 100.000 KRW.
· Los pagos a través de Woogy no son donaciones legales, por lo que no se emite recibo de donación con deducción fiscal.
· Woogy funciona en barrios de Corea. La app se muestra en el idioma de tu teléfono (9 idiomas, incluido el español) y puedes cambiarlo en Perfil > Idioma.
· Las pantallas muestran historias e importes de ejemplo.

Contacto: master@woopang.com
Operado por QUE Co., Ltd.""",
    shots=[
        ('Desliza historias<br>de tus <em>vecinos</em>', 'Solo aparece gente cerca de ti'),
        ('Qué se necesita<br>y en <em>qué tienda</em>', 'Productos, no dinero — los entrega la tienda'),
        ('Paga <em>por ellos</em><br>en una tienda local', 'Hasta 100.000 KRW por ayuda · transferencia a la tienda'),
        ('Se recoge con<br>un <em>código QR</em>', 'Sin intercambiar contactos ni cuentas'),
        ('Te llegan pruebas<br>y <em>agradecimientos</em>', 'Mira adónde llegó cada ayuda'),
        ('Solo se ven<br>como <em>un dibujo</em>', 'Nombres, teléfonos y direcciones son privados'),
        ('Tú eliges<br>tu <em>alcance</em>', 'De 10 a 100 km, en pasos de 1 km'),
        ('Las tiendas usan la app<br>en <em>modo tienda</em>', 'Toca dos veces el logo para la pantalla verde'),
    ])
C['vi'] = dict(
    play_name='Woogy - Thiên thần khu phố',
    play_short='Lướt xem câu chuyện hàng xóm, giúp họ bằng cách trả tiền cho cửa hàng gần nhà.',
    ios_name='Woogy: Thiên thần khu phố',
    ios_subtitle='Giúp hàng xóm qua cửa hàng',
    ios_promo='Lướt xem câu chuyện của hàng xóm và trả thay tiền món đồ họ cần tại cửa hàng gần nhà. Mỗi lần giúp đều có ảnh xác nhận và lời cảm ơn gửi lại.',
    ios_keywords='hàng xóm,khu phố,cửa hàng,giúp đỡ,sẻ chia,tử tế,lướt,câu chuyện,cộng đồng,hàn quốc,qr',
    whats_new='Màn hình ứng dụng giờ hiển thị theo ngôn ngữ của điện thoại: tiếng Hàn, Anh, Nhật, Trung (giản thể và phồn thể), Tây Ban Nha, Việt, Thái và Hindi. Bạn cũng có thể chọn trong Hồ sơ > Ngôn ngữ.\nHộp thoại xin quyền vị trí, máy ảnh và ảnh giờ đã có thêm tiếng Việt, tiếng Thái và tiếng Hindi. Ở các màn hình như đăng nhập, đăng ký, giờ bạn có thể vuốt sang phải để quay lại, kể cả khi bắt đầu trên ô nhập chữ.',
    description="""Lướt để sẻ chia — Woogy.

Lướt qua những thẻ câu chuyện do hàng xóm quanh bạn đăng lên. Chạm ♥ trên một thẻ, bạn có thể trả thay tiền món đồ hàng xóm cần tại cửa hàng gần nhà. Mỗi lần giúp, bạn nhận lại ảnh xác nhận sử dụng và lời cảm ơn.

■ Cách dùng
1. Lướt xem câu chuyện của hàng xóm trong phạm vi bạn chọn (10–100 km).
2. Chạm ♥ trên thẻ khiến bạn rung động — tài khoản ngân hàng của cửa hàng sẽ hiện ra. Chuyển tiền món đồ cho cửa hàng bằng ứng dụng ngân hàng rồi chạm «Đã chuyển». (Tối đa 100.000 KRW mỗi người mỗi lần)
3. Khi cửa hàng xác nhận đã nhận tiền, người nhận sẽ có mã nhận hàng (QR) và đến cửa hàng lấy đồ. Tiền chỉ đến tay cửa hàng.
4. Ảnh xác nhận sử dụng và lời cảm ơn (trái tim) sẽ gửi lại cho bạn.

■ Không ai biết bạn là ai
Tên, số điện thoại và địa chỉ không bao giờ hiển thị cho nhau — chỉ có một hình đại diện bạn chọn và chỉ số "độ ấm". Hàng xóm không cần trao đổi liên lạc hay tài khoản.

■ Cửa hàng dùng cùng một ứng dụng
Ở chế độ cửa hàng, cửa hàng xác nhận tiền chuyển đến và quét QR để trao đồ. Cửa hàng cũng có thể đăng quà tặng miễn phí cho hàng xóm.

■ Lưu ý
· Woogy không giữ cũng không nhận tiền. Tiền được chuyển thẳng từ người giúp đến cửa hàng.
· Trong giai đoạn thí điểm, mỗi lần giúp tối đa 100.000 KRW.
· Khoản trả thay qua Woogy không phải là khoản quyên góp theo luật, nên không có biên lai để khấu trừ thuế.
· Woogy dành cho các khu phố tại Hàn Quốc. Màn hình ứng dụng hiển thị theo ngôn ngữ của điện thoại (9 ngôn ngữ, có tiếng Việt) và có thể đổi trong Hồ sơ > Ngôn ngữ.
· Câu chuyện và số tiền trên màn hình chỉ là ví dụ.

Liên hệ: master@woopang.com
Vận hành: QUE Co., Ltd.""",
    shots=[
        ('Lướt xem câu chuyện<br>của <em>hàng xóm</em>', 'Chỉ hiện người ở gần bạn'),
        ('Thấy ngay <em>món cần</em><br>và cửa hàng nhận', 'Là hàng hóa, không phải tiền — cửa hàng trao tận tay'),
        ('<em>Trả thay</em> hàng xóm<br>tại cửa hàng gần nhà', 'Tối đa 100.000 KRW mỗi lần · chuyển khoản cho cửa hàng'),
        ('Nhận đồ bằng<br><em>mã QR</em>', 'Không cần trao đổi liên lạc hay tài khoản'),
        ('Nhận lại xác nhận và<br><em>lời cảm ơn</em>', 'Xem sự giúp đỡ của bạn đến đâu, từng lần một'),
        ('Gặp nhau chỉ qua<br><em>một hình vẽ</em>', 'Tên, số điện thoại, địa chỉ được giữ kín'),
        ('Bạn tự chọn<br><em>phạm vi</em>', 'Từ 10 đến 100 km, mỗi bước 1 km'),
        ('Cửa hàng dùng cùng app<br>ở <em>chế độ cửa hàng</em>', 'Chạm hai lần vào logo để mở màn hình xanh'),
    ])
C['th'] = dict(
    play_name='Woogy - นางฟ้าในละแวกบ้าน',
    play_short='ปัดดูเรื่องราวเพื่อนบ้าน แล้วช่วยด้วยการจ่ายค่าของให้ร้านใกล้บ้านแทน',
    ios_name='Woogy: นางฟ้าในละแวกบ้าน',
    ios_subtitle='ช่วยเพื่อนบ้านผ่านร้านใกล้บ้าน',
    ios_promo='ปัดดูเรื่องราวของเพื่อนบ้านใกล้ตัว แล้วจ่ายค่าของที่เขาต้องการให้ร้านใกล้บ้านแทน ทุกครั้งจะมีหลักฐานการใช้และคำขอบคุณส่งกลับมา',
    ios_keywords='เพื่อนบ้าน,ชุมชน,ร้านค้า,ช่วยเหลือ,แบ่งปัน,น้ำใจ,ปัด,เรื่องราว,เกาหลี,คิวอาร์',
    whats_new='หน้าจอแอปแสดงตามภาษาของโทรศัพท์แล้ว ได้แก่ เกาหลี อังกฤษ ญี่ปุ่น จีน (ตัวย่อและตัวเต็ม) สเปน เวียดนาม ไทย และฮินดี และเลือกเองได้ที่ โปรไฟล์ > ภาษา\nหน้าต่างขออนุญาตใช้ตำแหน่ง กล้อง และรูปภาพ แสดงเป็นภาษาเวียดนาม ไทย และฮินดีได้แล้ว ในหน้าจอเช่นเข้าสู่ระบบหรือสมัครสมาชิก ปัดไปทางขวาเพื่อย้อนกลับได้แล้ว แม้เริ่มปัดบนช่องพิมพ์ข้อความ',
    description="""ปัดเพื่อแบ่งปัน — Woogy

ปัดดูการ์ดเรื่องราวที่เพื่อนบ้านใกล้ตัวคุณโพสต์ไว้ แตะ ♥ บนการ์ด แล้วคุณจะจ่ายค่าสิ่งของที่เพื่อนบ้านต้องการให้ร้านใกล้บ้านแทนได้ ทุกครั้งจะมีรูปหลักฐานการใช้และคำขอบคุณส่งกลับมา

■ วิธีใช้
1. ปัดดูการ์ดเรื่องราวของเพื่อนบ้านในระยะที่คุณเลือก (10–100 กม.)
2. แตะ ♥ บนการ์ดที่คุณประทับใจ แล้วบัญชีธนาคารของร้านจะปรากฏ โอนค่าสิ่งของให้ร้านผ่านแอปธนาคาร แล้วแตะ «โอนแล้ว» (ไม่เกิน 100,000 วอนต่อคนต่อครั้ง)
3. เมื่อร้านยืนยันยอดโอน ผู้รับจะได้หมายเลขรับของ (QR) และไปรับของที่ร้าน เงินไปถึงร้านเท่านั้น
4. รูปหลักฐานการใช้และคำขอบคุณ (หัวใจ) จะส่งกลับมาหาคุณ

■ ไม่มีใครรู้ว่าคุณเป็นใคร
ชื่อ เบอร์โทร และที่อยู่จะไม่แสดงให้กันเห็น เห็นเพียงรูปที่เลือกไว้และค่า "ความอบอุ่น" เพื่อนบ้านไม่ต้องแลกเบอร์ติดต่อหรือเลขบัญชีกัน

■ ร้านค้าใช้แอปเดียวกัน
ในโหมดร้านค้า ร้านจะยืนยันยอดโอนและสแกน QR เพื่อส่งมอบสิ่งของ และยังโพสต์ของแจกฟรีให้เพื่อนบ้านได้ด้วย

■ ข้อควรรู้
· Woogy ไม่ถือหรือรับเงินใด ๆ การโอนเกิดขึ้นโดยตรงจากผู้ให้ไปยังร้าน
· ช่วงทดลองให้บริการ จำกัดการช่วยเหลือครั้งละไม่เกิน 100,000 วอน
· การจ่ายแทนผ่าน Woogy ไม่ใช่การบริจาคตามกฎหมาย จึงไม่มีใบเสร็จสำหรับลดหย่อนภาษี
· Woogy ให้บริการสำหรับชุมชนในเกาหลี หน้าจอแอปแสดงตามภาษาของโทรศัพท์ (9 ภาษา รวมภาษาไทย) และเปลี่ยนได้ที่ โปรไฟล์ > ภาษา
· เรื่องราวและจำนวนเงินบนหน้าจอเป็นเพียงตัวอย่าง

ติดต่อ: master@woopang.com
ดำเนินการโดย QUE Co., Ltd.""",
    shots=[
        ('ปัดดูเรื่องราว<br>ของ<em>เพื่อนบ้าน</em>', 'แสดงเฉพาะคนที่อยู่ใกล้คุณ'),
        ('เห็น<em>ของที่ต้องการ</em><br>และร้านที่รับของ', 'เป็นสิ่งของ ไม่ใช่เงินสด — ร้านเป็นผู้ส่งมอบ'),
        ('<em>จ่ายแทน</em>เพื่อนบ้าน<br>ที่ร้านใกล้บ้าน', 'ไม่เกิน 100,000 วอนต่อครั้ง · โอนเข้าบัญชีร้าน'),
        ('รับของด้วย<br><em>คิวอาร์โค้ด</em>', 'ไม่ต้องแลกเบอร์โทรหรือเลขบัญชี'),
        ('หลักฐานการใช้และ<br><em>คำขอบคุณ</em>ส่งกลับมา', 'ดูได้ทีละรายการว่าความช่วยเหลือไปถึงไหน'),
        ('เจอกันแค่<br><em>รูปประจำตัว</em>', 'ชื่อ เบอร์โทร และที่อยู่ไม่ถูกเปิดเผย'),
        ('เลือก<br><em>ระยะที่ดู</em>ได้เอง', '10–100 กม. ปรับทีละ 1 กม.'),
        ('ร้านใช้แอปเดียวกัน<br>ใน<em>โหมดร้านค้า</em>', 'แตะโลโก้สองครั้งเพื่อเปิดหน้าร้านสีเขียว'),
    ])
C['hi'] = dict(
    play_name='Woogy - पड़ोस के फ़रिश्ते',
    play_short='पड़ोसियों की कहानियाँ स्वाइप करें, पास की दुकान पर भुगतान करके मदद करें।',
    ios_name='Woogy: पड़ोस के फ़रिश्ते',
    ios_subtitle='पास की दुकान से पड़ोसी की मदद',
    ios_promo='पास के पड़ोसियों की कहानियाँ स्वाइप करें और उनकी ज़रूरत के सामान का भुगतान पास की दुकान पर उनकी जगह करें। हर मदद पर सबूत और धन्यवाद वापस आता है।',
    ios_keywords='पड़ोसी,मोहल्ला,दुकान,मदद,सहयोग,दया,स्वाइप,कहानियाँ,समुदाय,कोरिया,QR',
    whats_new='ऐप की स्क्रीन अब आपके फ़ोन की भाषा में दिखती हैं: कोरियाई, अंग्रेज़ी, जापानी, चीनी (सरल और पारंपरिक), स्पेनिश, वियतनामी, थाई और हिंदी। आप प्रोफ़ाइल > भाषा में खुद भी चुन सकते हैं।\nलोकेशन, कैमरा और फ़ोटो की अनुमति वाले संदेश अब वियतनामी, थाई और हिंदी में भी दिखते हैं। साइन-इन और साइन-अप जैसी स्क्रीन पर अब टेक्स्ट बॉक्स के ऊपर से भी दाईं ओर स्वाइप करके वापस जा सकते हैं।',
    description="""स्वाइप करके मदद करें — Woogy

अपने पास रहने वाले पड़ोसियों के कहानी कार्ड स्वाइप करें। किसी कार्ड पर ♥ दबाएँ और पड़ोसी को जिस सामान की ज़रूरत है, उसका भुगतान पास की दुकान को उनकी जगह करें। हर मदद पर इस्तेमाल के सबूत की फ़ोटो और धन्यवाद आपको वापस मिलता है।

■ ऐसे काम करता है
1. अपने चुने हुए दायरे (10–100 किमी) के भीतर पड़ोसियों के कहानी कार्ड स्वाइप करें।
2. जो कार्ड दिल को छू जाए, उस पर ♥ दबाएँ — दुकान का बैंक खाता दिखेगा। अपने बैंक ऐप से सामान की क़ीमत दुकान को ट्रांसफ़र करें और «भेज दिया» दबाएँ। (हर व्यक्ति, हर मदद 1,00,000 वॉन तक)
3. दुकान भुगतान की पुष्टि करती है, तो पाने वाले को पिकअप कोड (QR) मिलता है और वह दुकान से सामान ले लेता है। पैसा सिर्फ़ दुकान तक जाता है।
4. इस्तेमाल के सबूत की फ़ोटो और धन्यवाद (दिल) आपको वापस मिलते हैं।

■ आपकी पहचान छिपी रहती है
नाम, फ़ोन नंबर और पता एक-दूसरे को कभी नहीं दिखते — सिर्फ़ चुनी हुई तस्वीर और "गर्मजोशी" अंक दिखते हैं। पड़ोसियों को संपर्क या बैंक विवरण साझा करने की ज़रूरत नहीं होती।

■ दुकानें भी इसी ऐप में
दुकान मोड में दुकानें भुगतान की पुष्टि करती हैं और QR स्कैन करके सामान सौंपती हैं। वे पड़ोसियों के लिए मुफ़्त उपहार भी पोस्ट कर सकती हैं।

■ ध्यान दें
· Woogy पैसे न रखता है, न लेता है। ट्रांसफ़र सीधे मदद करने वाले से दुकान को जाता है।
· पायलट के दौरान हर मदद 1,00,000 वॉन तक सीमित है।
· Woogy से किया गया भुगतान क़ानूनी दान नहीं है, इसलिए टैक्स छूट वाली दान रसीद जारी नहीं होती।
· Woogy कोरिया के मोहल्लों के लिए है। ऐप की स्क्रीन आपके फ़ोन की भाषा में दिखती हैं (हिंदी समेत 9 भाषाएँ), और प्रोफ़ाइल > भाषा में बदली जा सकती हैं।
· स्क्रीन पर दिखी कहानियाँ और राशियाँ उदाहरण हैं।

संपर्क: master@woopang.com
संचालन: QUE Co., Ltd.""",
    shots=[
        ('पड़ोसियों की कहानियाँ<br><em>स्वाइप</em> करें', 'सिर्फ़ आपके पास के लोग दिखते हैं'),
        ('क्या चाहिए और<br><em>किस दुकान</em> से', 'नकद नहीं, सामान — दुकान ही सौंपती है'),
        ('पास की दुकान पर<br><em>उनकी जगह भुगतान</em>', 'हर मदद 1,00,000 वॉन तक · दुकान के खाते में ट्रांसफ़र'),
        ('<em>QR कोड</em> से<br>दुकान पर सामान लें', 'संपर्क या बैंक विवरण साझा नहीं होते'),
        ('इस्तेमाल का सबूत और<br><em>धन्यवाद</em> वापस आता है', 'हर मदद कहाँ पहुँची, देखें'),
        ('सिर्फ़ एक तस्वीर से<br><em>मिलते हैं</em>', 'नाम, फ़ोन नंबर और पता निजी रहते हैं'),
        ('अपना <em>दायरा</em><br>खुद चुनें', '10 से 100 किमी, 1 किमी के कदमों में'),
        ('दुकानें भी इसी ऐप में<br><em>दुकान मोड</em> से', 'हरी दुकान स्क्रीन के लिए लोगो पर दो बार टैप करें'),
    ])

now = json.load(open(sys.argv[1], encoding='utf-8'))['ko-KR']
C['ko']['description'] = now['fullDescription']
assert C['ko']['play_name'] == now['title'] and C['ko']['play_short'] == now['shortDescription'], 'ko 가 지금 Play 글과 다르다'
# 앱스토어는 ♥ 글자를 받지 않는다(2026-11 우기 1.0) — 언어별 낱말로
HEART = {
    'ko': [(' ♥ 를 누르면', ' 하트를 누르면'), ('카드에서 ♥ —', '카드에서 하트 —')],
    'en': [('Tap ♥', 'Tap the heart')],
    'ja': [('めくって ♥ を押すと', 'めくってハートを押すと'), ('気になるカードで ♥ — お店の口座が表示されます', '気になるカードでハートを押すと、お店の口座が表示されます')],
    'zh-Hans': [('点 ♥ ', '点爱心'), ('点 ♥，', '点爱心，')],
    'zh-Hant': [('點 ♥ ', '點愛心'), ('點 ♥，', '點愛心，')],
    'es': [('Toca ♥', 'Toca el corazón')],
    'vi': [('Chạm ♥', 'Chạm biểu tượng trái tim')],
    'th': [('แตะ ♥ ', 'แตะหัวใจ')],
    'hi': [('पर ♥ दबाएँ', 'पर दिल का निशान दबाएँ')],
}
for k, v in C.items():
    d = v['description']
    for a, b in HEART[k]:
        d = d.replace(a, b)
    assert '♥' not in d, (k, d[:200])
    v['ios_description'] = d
LIM = dict(play_name=30, play_short=80, description=4000, ios_name=30, ios_subtitle=30, ios_promo=170, ios_keywords=100, whats_new=500)
bad = 0
for k, v in C.items():
    row = []
    for f, n in LIM.items():
        L = len(v[f])
        row.append('%s %d/%d' % (f, L, n))
        if L > n:
            bad += 1
            print('  넘침', k, f, L, '>', n)
    if f'{len(v["ios_keywords"].encode("utf-8"))}' and len(v['ios_keywords'].encode('utf-8')) > 100:
        print('  (참고) 키워드 바이트', k, len(v['ios_keywords'].encode('utf-8')))
    assert len(v['shots']) == 8
    print(k.ljust(8), ' · '.join(row[:2] + row[3:7]))
json.dump(C, open(os.path.join(HERE, 'copy_all.json'), 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
print('넘침', bad)
