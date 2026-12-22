export const STRINGS = {
  en: {
    tagline: "Pieces made for warm days and long evenings.", privacy: "Privacy", terms: "Terms", shop: "Shop the collection", bag: "Bag", bagTitle: "Your bag",
    empty: "Your bag is empty.", all: "All", loadMore: "Show more", none: "Nothing here yet.", from: "From",
    size: "Size", color: "Color", pickSize: "Choose a size first.", add: "Add to bag", added: "Added to your bag", out: "Sold out",
    tryOn: "Try it on", close: "Close", useSize: "Use size", sizeChosen: "Size selected", back: "Back to shop",
    subtotal: "Subtotal", shipping: "Delivery", total: "Total", free: "Free", freeOver: "Free delivery over {amount}",
    checkout: "Checkout", remove: "Remove", fName: "Full name", fPhone: "Mobile number", fEmail: "Email (optional)",
    fGov: "Governorate", fCity: "City or area", fAddress: "Street address", fNotes: "Delivery notes (optional)",
    place: "Place order", placing: "Placing your order...", cod: "Cash on delivery",
    codNote: "You pay the courier in cash when your order arrives. We call you first to confirm it.",
    thanks: "Thank you, your order is placed", orderNo: "Order number", keepPhone: "Keep your phone nearby: we will call to confirm your delivery.",
    continue: "Continue shopping", soldOut: "Some items just sold out. Your bag was updated.",
    unavailable: "Some items are no longer available and were removed.", tooMany: "Too many attempts. Please wait a minute and try again.",
    generic: "Something went wrong. Please try again.", notFound: "This store could not be found.", productMissing: "This product is not available.",
    delivery: ["Cash on delivery", "Easy to confirm by phone", "Ships across Egypt"], review: "Order summary",
  },
  ar: {
    tagline: "قطع مصممة للأيام الدافئة والسهرات الطويلة.", privacy: "الخصوصية", terms: "الشروط", shop: "تسوّق المجموعة", bag: "الحقيبة", bagTitle: "حقيبتك",
    empty: "حقيبتك فارغة.", all: "الكل", loadMore: "عرض المزيد", none: "لا يوجد شيء هنا بعد.", from: "ابتداءً من",
    size: "المقاس", color: "اللون", pickSize: "اختر المقاس أولاً.", add: "أضف إلى الحقيبة", added: "تمت الإضافة إلى حقيبتك", out: "نفد المخزون",
    tryOn: "جرّبها عليك", close: "إغلاق", useSize: "اختيار المقاس", sizeChosen: "تم اختيار المقاس", back: "العودة للمتجر",
    subtotal: "المجموع الفرعي", shipping: "التوصيل", total: "الإجمالي", free: "مجاني", freeOver: "توصيل مجاني للطلبات فوق {amount}",
    checkout: "إتمام الطلب", remove: "حذف", fName: "الاسم بالكامل", fPhone: "رقم الموبايل", fEmail: "البريد الإلكتروني (اختياري)",
    fGov: "المحافظة", fCity: "المدينة أو المنطقة", fAddress: "العنوان بالتفصيل", fNotes: "ملاحظات للتوصيل (اختياري)",
    place: "تأكيد الطلب", placing: "جارٍ تسجيل طلبك...", cod: "الدفع عند الاستلام",
    codNote: "تدفع نقداً للمندوب عند وصول طلبك. سنتصل بك أولاً لتأكيده.",
    thanks: "شكراً لك، تم تسجيل طلبك", orderNo: "رقم الطلب", keepPhone: "خلّي موبايلك قريب: هنتصل بك لتأكيد موعد التوصيل.",
    continue: "متابعة التسوّق", soldOut: "نفدت بعض القطع للتو، وتم تحديث حقيبتك.",
    unavailable: "بعض القطع لم تعد متاحة وتمت إزالتها.", tooMany: "محاولات كثيرة. انتظر دقيقة ثم حاول مرة أخرى.",
    generic: "حدث خطأ ما. حاول مرة أخرى.", notFound: "تعذّر العثور على هذا المتجر.", productMissing: "هذا المنتج غير متاح.",
    delivery: ["الدفع عند الاستلام", "تأكيد سهل بالتليفون", "شحن لكل محافظات مصر"], review: "ملخص الطلب",
  },
};

const COLORS = {
  Black: ["#1d1f24", "أسود"], White: ["#f4f4f0", "أبيض"], Navy: ["#1f3350", "كحلي"], Olive: ["#6b7a4a", "زيتي"],
  Rose: ["#c98b8f", "وردي"], Sand: ["#cdb891", "رملي"], Sky: ["#a8c3da", "سماوي"], Charcoal: ["#3a3f47", "فحمي"],
  Ivory: ["#ece4d2", "عاجي"], Clay: ["#a8664c", "طيني"], Khaki: ["#8f8a5f", "خاكي"], Indigo: ["#2c3e6b", "نيلي"], Sage: ["#9aae8d", "مريمي"],
};
export const colorHex = (name) => COLORS[name]?.[0] ?? "#b9b4a8";
export const colorLabel = (name, lang) => (lang === "ar" ? COLORS[name]?.[1] ?? name : name);

export const GOVERNORATES = [
  ["Cairo", "القاهرة"], ["Giza", "الجيزة"], ["Alexandria", "الإسكندرية"], ["Qalyubia", "القليوبية"], ["Port Said", "بورسعيد"],
  ["Suez", "السويس"], ["Dakahlia", "الدقهلية"], ["Sharqia", "الشرقية"], ["Gharbia", "الغربية"], ["Monufia", "المنوفية"],
  ["Beheira", "البحيرة"], ["Kafr El Sheikh", "كفر الشيخ"], ["Damietta", "دمياط"], ["Ismailia", "الإسماعيلية"], ["Fayoum", "الفيوم"],
  ["Beni Suef", "بني سويف"], ["Minya", "المنيا"], ["Assiut", "أسيوط"], ["Sohag", "سوهاج"], ["Qena", "قنا"], ["Luxor", "الأقصر"],
  ["Aswan", "أسوان"], ["Red Sea", "البحر الأحمر"], ["New Valley", "الوادي الجديد"], ["Matrouh", "مطروح"],
  ["North Sinai", "شمال سيناء"], ["South Sinai", "جنوب سيناء"],
];

export function formatMoney(minor, currency, lang) {
  const value = minor / 100;
  return new Intl.NumberFormat(lang === "ar" ? "ar-EG" : "en-EG", {
    style: "currency", currency: currency || "EGP",
    minimumFractionDigits: Number.isInteger(value) ? 0 : 2, maximumFractionDigits: 2,
  }).format(value);
}

export const CONSENT = {
  en: {
    title: "Before we use your camera",
    points: [
      "Try-on uses your camera to see where your shoulders and body are, so the piece can be drawn on you.",
      "Your video is processed inside your browser, on your own device. It is not uploaded, recorded or stored.",
      "Size suggestions are estimates from one camera, not a guarantee of fit.",
      "You can turn the camera off at any time, and you can still buy without using it.",
    ],
    check: "I understand and I agree to use my camera for try-on.", accept: "Continue", cancel: "Not now",
  },
  ar: {
    title: "قبل ما نستخدم الكاميرا",
    points: [
      "التجربة بتستخدم الكاميرا عشان تعرف مكان كتافك وجسمك وترسم القطعة عليك.",
      "الفيديو بيتعالج جوه المتصفح على جهازك أنت. مش بيترفع ولا بيتسجّل ولا بيتخزّن.",
      "اقتراح المقاس تقدير من كاميرا واحدة، ومش ضمان إن المقاس هيظبط.",
      "تقدر تقفل الكاميرا في أي وقت، وتقدر تشتري من غير ما تستخدمها.",
    ],
    check: "فهمت وأوافق على استخدام الكاميرا للتجربة.", accept: "متابعة", cancel: "مش دلوقتي",
  },
};

// General templates supplied by the platform. The store owner is responsible for reviewing them with a legal adviser.
export const LEGAL = {
  en: {
    note: "This is a general template provided by the platform. The store owner should review it with a legal adviser before relying on it.",
    privacy: {
      title: "Privacy",
      sections: [
        ["About this page", "{store} sells fashion online. This page explains how your information is used when you order from this store."],
        ["What we collect", "When you place an order: your name, mobile number, optional email, delivery address and the items you order. We use them to confirm and deliver your order and to contact you about it."],
        ["Live try-on", "If you choose Try it on, your camera video is processed inside your browser on your own device. It is not uploaded, recorded or stored by the store or by the platform."],
        ["Who sees your details", "Your delivery details are shared with the courier delivering your order and with the people at the store who handle orders. We do not sell your data."],
        ["How long we keep it", "Order records are kept for as long as needed for delivery, returns, accounting and legal duties."],
        ["Your rights", "You can ask the store to show you, correct or delete your personal data. Contact the store using the details it provides."],
      ],
    },
    terms: {
      title: "Terms of sale",
      sections: [
        ["Ordering", "Orders are paid in cash on delivery. After you order, the store may call you to confirm your details before shipping."],
        ["Prices and availability", "Prices are shown in Egyptian pounds. A piece is reserved for you only once your order is placed, and orders can be declined if an item turns out to be unavailable."],
        ["Delivery", "Delivery fees are shown before you place your order. Please keep your phone available so the courier can reach you."],
        ["Returns", "Returns and exchanges follow the store's own policy, which the store will tell you when it confirms your order."],
        ["Try-on", "Live try-on is a visual preview. It does not guarantee how a piece will fit or look in real life."],
      ],
    },
  },
  ar: {
    note: "ده نموذج عام مقدّم من المنصة. على صاحب المتجر مراجعته مع مستشار قانوني قبل الاعتماد عليه.",
    privacy: {
      title: "الخصوصية",
      sections: [
        ["عن هذه الصفحة", "{store} بيبيع ملابس أونلاين. الصفحة دي بتوضح إزاي بنستخدم بياناتك لما تطلب من المتجر."],
        ["إيه اللي بنجمعه", "لما تسجّل طلب: اسمك ورقم موبايلك وبريدك (اختياري) وعنوان التوصيل والقطع اللي طلبتها. بنستخدمها لتأكيد طلبك وتوصيله والتواصل معاك بخصوصه."],
        ["تجربة القطعة بالكاميرا", "لو اخترت تجربة القطعة، فيديو الكاميرا بيتعالج جوه المتصفح على جهازك. المتجر والمنصة مش بيرفعوه ولا بيسجّلوه ولا بيخزّنوه."],
        ["مين بيشوف بياناتك", "بيانات التوصيل بتتشارك مع شركة الشحن اللي هتوصّل طلبك ومع العاملين في المتجر على الطلبات. إحنا مش بنبيع بياناتك."],
        ["بنحتفظ بيها قد إيه", "سجلات الطلبات بتتحفظ للمدة اللازمة للتوصيل والمرتجعات والمحاسبة والالتزامات القانونية."],
        ["حقوقك", "تقدر تطلب من المتجر إنه يوريك بياناتك أو يصححها أو يحذفها. تواصل مع المتجر بالبيانات اللي بيوفرها."],
      ],
    },
    terms: {
      title: "شروط البيع",
      sections: [
        ["الطلب", "الدفع عند الاستلام نقداً. بعد ما تطلب ممكن المتجر يتصل بيك لتأكيد بياناتك قبل الشحن."],
        ["الأسعار والتوافر", "الأسعار بالجنيه المصري. القطعة بتتحجز لك لما الطلب يتسجّل، وممكن الطلب يتعذّر لو القطعة طلعت غير متاحة."],
        ["التوصيل", "رسوم التوصيل بتظهر قبل ما تسجّل الطلب. خلّي موبايلك متاح عشان المندوب يوصلك."],
        ["الاسترجاع", "الاسترجاع والاستبدال حسب سياسة المتجر نفسه، وهيعرّفك بيها وقت تأكيد الطلب."],
        ["التجربة بالكاميرا", "تجربة القطعة معاينة بصرية. مش ضمان لشكلها أو مقاسها على الطبيعة."],
      ],
    },
  },
};
