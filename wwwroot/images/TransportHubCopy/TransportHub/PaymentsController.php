<?php

namespace App\Http\Controllers;

use App\Models\ShipmentRecord;
use Illuminate\Http\Request;

class PaymentsController extends Controller
{
    public function index() {
        // Fetch all shipment records with pending payments
        $pendingPayments = ShipmentRecord::where('payment_status', 'pending')
                                          ->pluck('calculatedPayment');

        return view('payments.index', compact('pendingPayments'));
    }
} 