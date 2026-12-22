import { useEffect } from "react";
import { Route, Routes, useLocation, useParams } from "react-router";
import { Header } from "./components/Header";
import { Notice } from "./components/Notice";
import { AccountPage, ForgotPasswordPage, RegisterPage, ResetPasswordPage, SignInPage } from "./pages/AccountPages";
import { CartPage } from "./pages/CartPage";
import { CatalogPage } from "./pages/CatalogPage";
import { CheckoutPage, OrderPlacedPage } from "./pages/CheckoutPages";
import { NotFoundPage } from "./pages/NotFoundPage";
import { ProductPage } from "./pages/ProductPage";
import { ShopProvider } from "./shop";

export function App() {
    const { pathname } = useLocation();
    useEffect(() => {
        window.scrollTo(0, 0);
    }, [pathname]);

    return (
        <ShopProvider>
            <Header />
            <Notice />
            <main className="mx-auto w-full max-w-7xl flex-1 px-4 pt-6 pb-16 sm:px-8 sm:pt-8">
                <Routes>
                    <Route index element={<CatalogPage />} />
                    <Route path="category/:id" element={<ById page={id => <CatalogPage key={id} categoryId={id} />} />} />
                    <Route path="product/:id" element={<ById page={id => <ProductPage key={id} id={id} />} />} />
                    <Route path="cart" element={<CartPage />} />
                    <Route path="checkout" element={<CheckoutPage />} />
                    <Route path="order-placed" element={<OrderPlacedPage />} />
                    <Route path="sign-in" element={<SignInPage />} />
                    <Route path="account" element={<AccountPage />} />
                    <Route path="register" element={<RegisterPage />} />
                    <Route path="forgot-password" element={<ForgotPasswordPage />} />
                    <Route path="reset-password" element={<ResetPasswordPage />} />
                    <Route path="*" element={<NotFoundPage />} />
                </Routes>
            </main>
            <footer className="bg-surface text-muted">
                <p className="mx-auto max-w-7xl px-4 py-6 sm:px-8">Asp Core E-shop</p>
            </footer>
        </ShopProvider>
    );
}

function ById({ page }: { page: (id: number) => React.ReactNode }) {
    const { id = "" } = useParams();
    return /^\d{1,9}$/.test(id) ? page(Number(id)) : <NotFoundPage />;
}
