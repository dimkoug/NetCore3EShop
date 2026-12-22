# Remaining tasks

## Offers

- [ ] Email customers about abandoned carts, birthdays and vouchers (needs a real email sender)
- [ ] Take back points, credit, cashback and vouchers when an order is cancelled or deleted
- [ ] Give loyalty groups such as Gold automatically, for example by yearly spend
- [ ] Confirm email addresses, so that referral rewards cannot be earned with made-up accounts
- [ ] A form for special prices per product (they can only be seeded)

## Shop

- [ ] Card payments: bank transfer and cash on delivery are only recorded with the order
- [ ] A real email sender (messages are currently discarded)
- [ ] Decide what happens to a product that is unpublished while it is in a cart: both shops still show and sell it
- [ ] Public pages for blog, events, press releases and offers (still empty in the MVC shop, missing in React)
- [ ] API for blog, events and the other content
- [ ] One cart for both shops
- [ ] Renew the access token in the React shop (customers sign in again after an hour)

## Operations

- [ ] Keep sessions outside the memory of `web`: a restart empties the MVC carts, and only one copy can run
- [ ] Find out why the .NET apps sometimes crash without a message: `web` once with exit code 139 after an owner signed
      in, `api` once a second after its first requests. Docker restarted both. Not reproduced in about 100 fresh starts;
      switch on crash dumps (`DOTNET_DbgEnableMiniDump=1`) to catch the next one
