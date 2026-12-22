# Demo stores: setup and a five-minute walkthrough

Three fictional stores run on the same platform, each isolated from the others. They exist so the product can be shown and tested end to end.

| Store | Address | Language | Merchant login |
| --- | --- | --- | --- |
| Nile Atelier (women's wear) | http://nile-atelier.localhost:5173 | English | owner@nile-atelier.demo |
| Cairo Street (streetwear) | http://cairo-street.localhost:5173 | English | owner@cairo-street.demo |
| ظلال، أزياء محتشمة (modest fashion) | http://zilal-modest.localhost:5173 | Arabic, right to left | owner@zilal.demo |

Password for every demo merchant: `Demo#Pass2026`. Demo data only ever loads in the Development environment.

## One-time setup
```powershell
dotnet ef migrations add DemoSupport --project src/Platform.Api
dotnet ef database update --project src/Platform.Api
dotnet run --project src/Platform.Api -- seed-demo      # creates the stores, products, stock and orders, then exits
```
Running it again skips stores that already exist. To start over, drop the database (`dotnet ef database drop --project src/Platform.Api --force`), update it and seed again.

## Run
Terminal 1: `dotnet run --project src/Platform.Api` (API on http://localhost:51520).
Terminal 2: `cd web; npm install; npm run dev` (web on http://localhost:5173). Restart it after pulling, because the proxy settings changed.

Open http://localhost:5173 for the hub with links to the three stores. `*.localhost` addresses count as a secure context, which is why the camera works there and would not on other dev domains.

## Five-minute walkthrough
1. Open Nile Atelier. Browse, filter by category, switch language with the button in the header.
2. Open a dress, pick a colour and a size. Sold-out sizes are disabled.
3. Press **Try it on**, allow the camera, see the piece on you live, then **Measure my size** and **Use size**.
4. Add to bag, open the bag, check the delivery fee and the free-delivery threshold, then **Checkout**.
5. Fill in the form (any Egyptian mobile number such as 01012345678) and place the order. It is cash on delivery.
6. Open the Arabic store to show right-to-left layout and Arabic product pages.
7. Open http://localhost:5173/admin and sign in as the store's merchant. The dashboard shows sales, open orders, cash to collect and low stock.
8. Open **Orders**, find the order you just placed (status Placed), press **Message on WhatsApp** to see the confirmation message in Arabic, then **Confirm order**, **Mark as shipped**, **Mark as delivered** and **Record cash collected**. Cancelling or marking a return puts the stock back.
9. Open **Inventory**, adjust a size's stock and open its **History**: every change is in the ledger, including the sale from step 5.
10. Open **Products**, create a product with a few variants and publish it; refresh the storefront and it is there. Set **Live try-on** to show the try-on button.

## What each demo store contains
7 to 8 products with 2 colours and 4 sizes each, categories, opening stock (a few sizes are sold out on purpose), shipping rules, and 14 orders in different states spread over the last two weeks.

## Team and activity (walkthrough add-on)
1. Open the dashboard sign-in page, choose **Create an account**, and register `support@demo.test` (any email, password of 10 or more characters). Sign out.
2. Sign in as `owner@nile-atelier.demo`, open **Team**, add `support@demo.test` as **Support agent**.
3. Sign in as the support agent: they see Orders and can confirm them, but Products, Inventory, Settings and Team are not for them.
4. Back as the owner, suspend the support agent and refresh their window: access ends immediately. Open **Activity** to see every change with who made it.
