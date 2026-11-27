import { Routes } from '@angular/router';
import { LandingComponent } from './pages/landing.component';
import { AuthComponent } from './pages/auth.component';
import { DashboardComponent } from './pages/dashboard.component';
import { ChatComponent } from './pages/chat.component';

export const routes: Routes = [
  { path: '', component: LandingComponent },
  { path: 'auth', component: AuthComponent },
  { path: 'dashboard', component: DashboardComponent },
  { path: 'b/:slug', component: ChatComponent },
  { path: '**', redirectTo: '' }
];
