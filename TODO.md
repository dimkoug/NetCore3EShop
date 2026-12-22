# Remaining tasks

## Offers

- [ ] Email customers about abandoned carts, birthdays and vouchers
- [ ] Give loyalty groups such as Gold automatically, for example by yearly spend
- [ ] Confirm email addresses, so that referral rewards cannot be earned with made-up accounts
- [ ] A form for special prices per product (they can only be seeded)

## Shop

- [ ] Card payments: bank transfer and cash on delivery are only recorded with the order
- [ ] Set a real mail server in `.env` before opening the shop; until then emails only show at http://localhost:5083
- [ ] Public pages for blog, events, press releases and offers (still empty in the MVC shop, missing in React)
- [ ] API for blog, events and the other content
- [ ] Delete carts of visitors who never came back

## After the move to React, in this order

- [ ] Finding products: sorting, filters for price and brand, suggestions while typing
- [ ] Orders and stock: "Your orders", order status, cancelling and returns, stock, saved addresses
- [ ] Reviews with stars from buyers, approved by the owner
- [ ] Wish list, save for later, recently viewed, "bought together"
- [ ] Variants: one product page with a choice of colour and size
- [ ] Card payments (see above): needs a contract with a payment provider first

## Security

- [ ] Require two-step sign-in for owners; until then every owner should turn it on
- [ ] End the sign-in on the server when a customer signs out of the MVC shop too; a stolen cookie keeps working until it
      expires or the password changes
- [ ] Remove the scripts in `wwwroot/js` that no page uses, such as the old CKEditor 4

## Operations

- [ ] See whether the .NET apps still crash (exit code 139). The dump of 2026-12-22 shows a fault inside .NET 11.0.1: the
      background thread of tiered compilation was inlining a method (`CEEInfo::getArgType`,
      `ClassLoader::LoadTypeDefOrRefThrowing`). `DOTNET_TieredCompilation=0` in `docker-compose.yml` removes that thread,
      but it is not proven to cure the fault. Report it to dotnet/runtime if it returns, and try without the setting
      after an update of .NET
