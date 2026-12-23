import { lazy, Suspense, useEffect } from "react";
import { Route, Routes, useLocation, useParams } from "react-router";
import { Footer } from "./components/Footer";
import { Header } from "./components/Header";
import { Notice } from "./components/Notice";
import { AccountPage, ForgotPasswordPage, RegisterPage, ResetPasswordPage, SignInPage } from "./pages/AccountPages";
import { CartPage } from "./pages/CartPage";
import { CatalogPage } from "./pages/CatalogPage";
import { CheckoutPage, OrderPlacedPage } from "./pages/CheckoutPages";
import { HomePage } from "./pages/HomePage";
import { NotFoundPage } from "./pages/NotFoundPage";
import { ProductPage } from "./pages/ProductPage";
import { ShopProvider } from "./shop";

// Customers never need it, so it is loaded on its own.
const ManageApp = lazy(() => import("./manage/ManageApp"));

export function App() {
    const { pathname } = useLocation();
    useEffect(() => {
        window.scrollTo(0, 0);
    }, [pathname]);

    return (
        <ShopProvider>
            <Routes>
                <Route path="manage/*" element={<Suspense><ManageApp /></Suspense>} />
                <Route path="*" element={<Shop />} />
            </Routes>
        </ShopProvider>
    );
}

function Shop() {
    return (
        <>
            <Header />
            <Notice />
            <main className="flex flex-1 flex-col">
                <Routes>
                    <Route index element={<HomePage />} />
                    <Route path="products" element={<CatalogPage />} />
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
            <Footer />
        </>
    );
}

function ById({ page }: { page: (id: number) => React.ReactNode }) {
    const { id = "" } = useParams();
    return /^\d{1,9}$/.test(id) ? page(Number(id)) : <NotFoundPage />;
}
